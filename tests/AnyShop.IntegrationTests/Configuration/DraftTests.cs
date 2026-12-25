using System.Net;
using AnyShop.Common.Domain;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Configuration.Application.Drafts.GetDrafts;
using AnyShop.Modules.Identity.Application.Auditing.GetAuditValues;
using AnyShop.Modules.Catalog.Application.Products;
using AnyShop.Modules.Catalog.Application.ProductTypes;
using AnyShop.Modules.Configuration.Application.Drafts.GetDraft;
using AnyShop.Modules.Configuration.Application.Versions.GetConfiguration;
using AnyShop.Modules.Configuration.Application.Versions.GetVersion;
using AnyShop.Modules.Identity.Application.Auditing.GetAuditLog;
using Npgsql;using AnyShop.Modules.Configuration.Contracts;

namespace AnyShop.IntegrationTests.Configuration;

/// <summary>Rules 9.3 and 9.4, edge case 12, and what publishing does to products that exist.</summary>
public sealed class DraftTests : IAsyncLifetime
{
    private readonly Shop _shop = new();

    private HttpClient Owner => _shop.Owner;

    public ValueTask InitializeAsync() => _shop.InitializeAsync();

    public ValueTask DisposeAsync() => _shop.DisposeAsync();

    [Fact]
    public async Task A_draft_changes_nothing_until_it_is_published()
    {
        var draft = await Owner.CreateDraftAsync(Comic());
        Assert.Equal(("Open", 1, false), (draft.Status, draft.Revision, draft.IsOutdated));
        Assert.Equal(("productTypes", "comic", "Added"), draft.Preview.Select(d => (d.Section, d.Key, d.Kind)).Single());
        Assert.Empty(draft.Problems);

        Assert.Equal("not_approved", (await Owner.DraftActionAsync(draft, "publish")).ErrorCode);
        Assert.Equal(HttpStatusCode.OK, (await Owner.DraftActionAsync(draft, "approve")).Status);
        Assert.Null(await FindTypeAsync("comic"));

        var published = (await Owner.DraftActionAsync(draft, "publish")).Read<DraftResponse>();
        Assert.Equal(("Published", 3), (published.Status, published.PublishedVersion));
        Assert.False((await FindTypeAsync("comic"))!.IsArchived);
        Assert.Equal("draft_closed", (await Owner.DraftActionAsync(draft, "publish")).ErrorCode);
        Assert.Equal(3, (await GetConfigurationAsync()).Version);
    }

    [Fact]
    public async Task Edge_case_12_a_draft_edited_after_approval_cannot_be_published()
    {
        var draft = await Owner.CreateDraftAsync(Comic());
        await Owner.DraftActionAsync(draft, "approve");

        var edited = (await Owner.EditDraftAsync(draft, Comic("Manga"))).Read<DraftResponse>();

        Assert.Equal((2, null), (edited.Revision, edited.Approval));
        Assert.Equal("draft_edited", (await Owner.DraftActionAsync(draft, "publish")).ErrorCode);
        Assert.Equal("not_approved", (await Owner.DraftActionAsync(edited, "publish")).ErrorCode);
        // Approving the revision the person saw does not approve the newer one.
        Assert.Equal("draft_edited", (await Owner.DraftActionAsync(draft, "approve")).ErrorCode);
        Assert.Null(await FindTypeAsync("comic"));
    }

    [Fact]
    public async Task Edge_case_12_an_edit_at_the_same_moment_as_publishing_is_never_published_unseen()
    {
        for (var round = 0; round < 8; round++)
        {
            var key = $"comic-{round}";
            var draft = await Owner.CreateDraftAsync(Type(key, $"Approved {round}"));
            await Owner.DraftActionAsync(draft, "approve");

            var replies = await _shop.Database.OverlapAsync(
                "SELECT pg_advisory_xact_lock(hashtextextended('configuration', 0))",
                () => Owner.DraftActionAsync(draft, "publish"),
                () => Owner.EditDraftAsync(draft, Type(key, $"Sneaky {round}")));

            Assert.Single(replies, r => r.Status == HttpStatusCode.OK);
            Assert.Contains((await FindTypeAsync(key))?.Name, new[] { null, $"Approved {round}" });
        }
    }

    [Fact]
    public async Task A_draft_made_for_an_older_version_must_be_updated_and_approved_again()
    {
        var first = await Owner.CreateDraftAsync(Comic());
        var second = await Owner.CreateDraftAsync(Type("magazine", "Magazine"));
        await Owner.DraftActionAsync(first, "approve");
        await Owner.DraftActionAsync(second, "approve");

        var replies = await _shop.Database.OverlapAsync(
            "SELECT pg_advisory_xact_lock(hashtextextended('configuration', 0))",
            () => Owner.DraftActionAsync(first, "publish"),
            () => Owner.DraftActionAsync(second, "publish"));

        Assert.Single(replies, r => r.Status == HttpStatusCode.OK);
        Assert.Single(replies, r => r.ErrorCode == "draft_outdated");
        var late = replies[0].Status == HttpStatusCode.OK ? second : first;
        var moved = (await Owner.DraftActionAsync(late, "move-to-current")).Read<DraftResponse>();
        Assert.Equal((2, 3, false, null), (moved.Revision, moved.BaseVersion, moved.IsOutdated, moved.Approval));
        await Owner.DraftActionAsync(moved, "approve");
        Assert.Equal(HttpStatusCode.OK, (await Owner.DraftActionAsync(moved, "publish")).Status);
        Assert.NotNull(await FindTypeAsync("comic"));
        Assert.NotNull(await FindTypeAsync("magazine"));
    }

    [Fact]
    public async Task Rolling_back_archives_a_new_type_and_keeps_its_products_working()
    {
        await Owner.PublishAsync(Comic());
        var type = (await FindTypeAsync("comic"))!;
        var product = (await _shop.PostAsync("/api/products", Product(type.Id))).Read<ProductResponse>();
        var variantId = product.Variants.Single().Id;
        await _shop.ReceiveAsync(variantId, 2, 5_000);

        var preview = await _shop.GetAsync<VersionResponse>("/api/configuration/versions/2");
        Assert.Equal(("comic", "Removed"), preview.RollBackPreview.Select(d => (d.Key, d.Kind)).Single());
        var rolledBack = await Owner.RollBackAsync(toVersion: 2, currentVersion: 3);
        var again = await Owner.RollBackAsync(toVersion: 2, currentVersion: 3);

        var version = rolledBack.Read<VersionResponse>();
        Assert.Equal((HttpStatusCode.Created, 4, "RollBack", 2), (rolledBack.Status, version.Number, version.Source, version.RestoredVersion));
        Assert.Equal("version_changed", again.ErrorCode);
        Assert.True((await FindTypeAsync("comic"))!.IsArchived);
        Assert.Contains("archived", (await _shop.PostAsync("/api/products", Product(type.Id))).Body);
        await _shop.SellOkAsync(variantId, total: 10_000);

        // Going forward again brings back the same type, not a copy.
        Assert.Equal(HttpStatusCode.Created, (await Owner.RollBackAsync(toVersion: 3, currentVersion: 4)).Status);
        var restored = (await FindTypeAsync("comic"))!;
        Assert.Equal((type.Id, false), (restored.Id, restored.IsArchived));
    }

    [Fact]
    public async Task A_change_that_would_break_existing_products_is_refused()
    {
        await Owner.PublishAsync(Comic());
        var type = (await FindTypeAsync("comic"))!;
        Assert.Equal(HttpStatusCode.Created, (await _shop.PostAsync("/api/products", Product(type.Id))).Status);

        var draft = await Owner.CreateDraftAsync(new Change("productTypes", "comic", new
        {
            name = "Comic",
            attributes = new object[]
            {
                new { key = "pages", name = "Pages", kind = "Text" },
                new { key = "cover", name = "Cover", kind = "Choice", choices = new[] { "Soft" } },
            },
        }));

        Assert.Equal(["attributes.0", "attributes.1"], draft.Problems.Select(p => p.Field));
        var refused = await Owner.DraftActionAsync(draft, "approve");
        Assert.Equal((HttpStatusCode.Conflict, "configuration_invalid"), (refused.Status, refused.ErrorCode));
        Assert.Contains("already have a value for", refused.Body);

        // Dropping the attribute is fine: it is archived and the product keeps its value.
        await Owner.PublishAsync(new Change("productTypes", "comic", new { name = "Comic", attributes = Array.Empty<object>() }));
        Assert.All((await FindTypeAsync("comic"))!.Attributes, a => Assert.True(a.IsArchived));
        var product = (await _shop.GetAsync<List<ProductResponse>>("/api/products")).Single(p => p.ProductTypeId == type.Id);
        Assert.Equal("Hard", product.Attributes["cover"]!.GetValue<string>());

        // Even after that, the key cannot come back with another meaning.
        var reused = await Owner.CreateDraftAsync(new Change("productTypes", "comic", new
        {
            name = "Comic", attributes = new[] { new { key = "pages", name = "Has pages", kind = "YesNo" } },
        }));
        Assert.Single(reused.Problems);
    }

    [Fact]
    public async Task Products_created_while_a_type_changes_never_keep_values_of_the_old_kind()
    {
        for (var round = 0; round < 6; round++)
        {
            var key = $"race-{round}";
            await Owner.PublishAsync(Type(key, key, "Number"));
            var type = (await FindTypeAsync(key))!;
            var draft = await Owner.CreateDraftAsync(Type(key, key, "YesNo"));
            await Owner.DraftActionAsync(draft, "approve");

            var replies = await _shop.Database.OverlapAsync($"SELECT 1 FROM product_types WHERE id = '{type.Id}' FOR UPDATE",
                () => Owner.DraftActionAsync(draft, "publish"),
                () => _shop.PostAsync("/api/products", new
                {
                    productTypeId = type.Id, name = "X", sku = key, price = 1, attributes = new { x = 5 },
                }));

            Assert.Single(replies, r => (int)r.Status < 300);
        }
    }

    [Theory]
    [InlineData("""{"name":"","attributes":[]}""", "name")]
    [InlineData("""{"name":"Book","attributes":[]}""", "name")]
    [InlineData("""{"name":"X"}""", "attributes")]
    [InlineData("""{"name":"X","attributes":null}""", "attributes")]
    [InlineData("""{"name":"X","attributes":[null]}""", "attributes")]
    [InlineData("""{"name":"X","attributes":[{"key":"a","name":"A"}]}""", "attributes.0")]
    [InlineData("""{"name":"X","attributes":[{"key":"a","name":"A","kind":"Text","choices":["B"]}]}""", "attributes.0")]
    [InlineData("""{"name":"X","attributes":[{"key":"a","name":"A","Kind":"Text"}]}""", "")]
    [InlineData("""{"name":"X","attributes":[{"key":"a","name":"A","kind":"text"}]}""", "")]
    [InlineData("""{"name":"X","attributes":[{"key":"a","name":"A","kind":"Text, Number"}]}""", "")]
    [InlineData("""{"name":"X","attributes":[{"key":"a","name":"A","kind":"Text","Required":true}]}""", "")]
    [InlineData("""{"name":"X","attributes":[{"key":"Bad Key","name":"A","kind":"Text"}]}""", "attributes.0")]
    [InlineData("""{"name":"X","attributes":[{"key":"a","name":"A","kind":"Text"},{"key":"a","name":"B","kind":"Text"}]}""", "attributes.1")]
    [InlineData("""{"name":"X","attributes":[{"key":"a","name":"A","kind":"Choice"}]}""", "attributes.0")]
    [InlineData("""{"name":"X","attributes":[{"key":"a","name":"A","kind":"Colour"}]}""", "")]
    [InlineData("""{"name":"X","trackingMode":"Weight","attributes":[]}""", "")]
    [InlineData("""{"name":"X","attributes":[],"taxRate":101}""", "taxRate")]
    [InlineData("""{"name":"X","attributes":[],"options":[{"key":"a","name":"A"},{"key":"b","name":"a"}]}""", "options.1")]
    [InlineData("""{"name":"X","attributes":[],"price":5}""", "")]
    public async Task Mistakes_in_a_product_type_are_shown_and_block_the_approval(string value, string field)
    {
        var draft = await Owner.CreateDraftAsync(new Change("productTypes", "x", System.Text.Json.Nodes.JsonNode.Parse(value)));

        Assert.Equal(("productTypes", field), (draft.Problems[0].Section, draft.Problems[0].Field));
        Assert.Equal("configuration_invalid", (await Owner.DraftActionAsync(draft, "approve")).ErrorCode);
    }

    /// <summary>The database reads names without looking at capital letters, so nobody could open such a draft again.</summary>
    [Fact]
    public async Task A_name_that_differs_only_in_capital_letters_is_refused_at_once()
    {
        var reply = await _shop.PostAsync("/api/configuration/drafts", new
        {
            title = "Twice", changes = new[] { new { section = "productTypes", key = "x", value = System.Text.Json.Nodes.JsonNode.Parse("""{"name":"X","Name":"Y","attributes":[]}""") } },
        });
        Assert.Equal(HttpStatusCode.BadRequest, reply.Status);
        Assert.Contains("cannot repeat a field", reply.Body);
    }

    [Fact]
    public async Task The_preview_shows_what_will_be_published_including_what_is_easy_to_miss()
    {
        await Owner.PublishAsync(Comic());
        var type = (await FindTypeAsync("comic"))!;
        Assert.Equal(HttpStatusCode.Created, (await _shop.PostAsync("/api/products", Product(type.Id))).Status);

        // The same name with another key looks like nothing, but products lose the attribute.
        var renamedKey = await Owner.CreateDraftAsync(new Change("productTypes", "comic", new
        {
            name = "Comic", attributes = new[] { new { key = "page-count", name = "Pages", kind = "Number", required = true } },
        }));
        Assert.Equal(
            [
                ("Name", "Comic", "Comic"),
                ("Stock is counted by", "Pieces", "Pieces"), ("Sold by", "The piece", "The piece"),
                ("Tax rate", "0%", "0%"),
                ("Attribute pages", "Pages: Number, optional", "Archived: existing products keep their value, new ones do not have it"),
                ("Attribute cover", "Cover: Choice, required, choices: Hard / Soft", "Archived: existing products keep their value, new ones do not have it"),
                ("Attribute page-count", null, "Pages: Number, required"),
            ],
            renamedKey.Preview.Single().Lines.Select(l => (l.Label, l.Before, l.After)));

        // The order of attributes decides how the form looks.
        var swapped = await Owner.CreateDraftAsync(new Change("productTypes", "comic", new
        {
            name = "Comic",
            attributes = new object[]
            {
                new { key = "cover", name = "Cover", kind = "Choice", required = true, choices = new[] { "Hard", "Soft" } },
                new { key = "pages", name = "Pages", kind = "Number" },
            },
        }));
        Assert.Equal(new DescriptionLine("Order of attributes", "Pages, Cover", "Cover, Pages"), swapped.Preview.Single().Lines.Single(l => l.Before != l.After));

        // Reusing the key of an archived type turns its products into something else.
        await Owner.PublishAsync(new Change("productTypes", "comic", null));
        Assert.Contains((await GetConfigurationAsync()).RetiredKeys, r => (r.Section, r.Key, r.Name) == ("productTypes", "comic", "Comic"));
        var socks = await Owner.CreateDraftAsync(new Change("productTypes", "comic", new
        {
            name = "Socks", attributes = new[] { new { key = "pages", name = "Shoe size", kind = "Number" } },
        }));
        var preview = socks.Preview.Single();
        Assert.Contains("archived product type \"Comic\"", Assert.Single(preview.Warnings));
        Assert.Contains("1 existing products become products of \"Socks\"", preview.Warnings[0]);
        Assert.Contains(preview.Lines, l => (l.Before, l.After) == ("Pages: Number, optional", "Shoe size: Number, optional"));
    }

    [Fact]
    public async Task Bringing_back_an_archived_attribute_is_announced()
    {
        await Owner.PublishAsync(Comic());
        await Owner.PublishAsync(new Change("productTypes", "comic", new { name = "Comic", attributes = Array.Empty<object>() }));
        Assert.Contains((await GetConfigurationAsync()).RetiredKeys, r => r.Key == "comic/pages");

        var draft = await Owner.CreateDraftAsync(Comic());

        Assert.Equal(2, draft.Preview.Single().Warnings.Count);
        Assert.Contains("archived attribute \"Pages\"", draft.Preview.Single().Warnings[0]);
    }

    [Fact]
    public async Task Oversized_drafts_are_refused_before_they_cost_anything()
    {
        var many = await Owner.SendAsync(HttpMethod.Post, "/api/configuration/drafts", new { title = "X", changes = new object[50_000] });
        var empty = await Owner.SendAsync(HttpMethod.Post, "/api/configuration/drafts",
            new { title = "X", changes = Enumerable.Repeat(new { }, 50_000) });
        var large = await Owner.SendAsync(HttpMethod.Post, "/api/configuration/drafts",
            new { title = "X", changes = new[] { new Change("productTypes", "x", new { name = new string('x', 250_000) }) } });
        var lines = await _shop.PostAsync("/api/counter-sales/quote", new { lines = Enumerable.Range(0, 5_000).Select(_ => new { variantId = Guid.NewGuid() }) });

        Assert.All([many, empty, large, lines], reply =>
        {
            Assert.Equal(HttpStatusCode.BadRequest, reply.Status);
            Assert.True(reply.Body.Length < 20_000, $"The answer has {reply.Body.Length} characters.");
        });
    }

    [Fact]
    public async Task Price_changes_at_the_same_time_are_logged_in_the_order_they_happened()
    {
        var book = await _shop.AddBookAsync();

        await _shop.Database.OverlapAsync($"SELECT 1 FROM variants WHERE id = '{book}' FOR UPDATE",
            [.. new[] { 100m, 200m, 300m }.Select(price => (Func<Task<bool>>)(async () =>
            {
                await _shop.ChangePriceAsync(book, price);
                return true;
            }))]);

        var log = (await _shop.GetAsync<List<AuditEntryResponse>>("/api/audit-log")).Where(e => e.Action == "price.changed").Reverse().ToList();
        var last = "80000";
        foreach (var entry in log)
        {
            var values = await GetValuesAsync(entry.Id);
            Assert.Equal(last, values.Before!["price"]!.GetValue<string>());
            last = values.After!["price"]!.GetValue<string>();
        }

        Assert.Equal(3, log.Count);
        Assert.Equal(last, DecimalText.Format((await _shop.GetVariantAsync(book)).Price));
    }

    [Fact]
    public async Task Drafts_are_listed_page_by_page_and_open_ones_are_never_buried()
    {
        var first = await Owner.CreateDraftAsync();
        for (var i = 0; i < 101; i++)
        {
            await Owner.CreateDraftAsync();
        }

        var page = await _shop.GetAsync<List<DraftSummaryResponse>>("/api/configuration/drafts?isOpen=true");
        var next = await _shop.GetAsync<List<DraftSummaryResponse>>($"/api/configuration/drafts?isOpen=true&before={page[^1].Id}");
        Assert.Equal((100, 2, first.Id), (page.Count, next.Count, next[^1].Id));
        Assert.Single(await _shop.GetAsync<List<DraftSummaryResponse>>("/api/configuration/drafts?isOpen=false"));
    }

    [Fact]
    public async Task Unknown_sections_and_features_and_empty_drafts_are_refused()
    {
        var section = await Owner.SendAsync(HttpMethod.Post, "/api/configuration/drafts",
            new { title = "X", changes = new[] { new Change("prices", "x", new { }) } });
        Assert.Equal(HttpStatusCode.BadRequest, section.Status);

        var feature = await Owner.CreateDraftAsync(new Change("features", "time-travel", new { enabled = true }));
        Assert.Contains("There is no feature", Assert.Single(feature.Problems).Message);

        var nothing = await Owner.CreateDraftAsync(new Change("productTypes", "never-existed", null));
        Assert.Equal("nothing_to_publish", (await Owner.DraftActionAsync(nothing, "approve")).ErrorCode);
    }

    [Theory]
    [InlineData("product_types", "INSERT")]
    [InlineData("configuration_versions", "INSERT")]
    [InlineData("configuration_drafts", "UPDATE")]
    [InlineData("audit_entries", "INSERT")]
    public async Task Publishing_that_fails_at_any_step_changes_nothing(string table, string operation)
    {
        var draft = await Owner.CreateDraftAsync(Comic());
        await Owner.DraftActionAsync(draft, "approve");
        var entries = await _shop.CountAsync("audit_entries");
        await _shop.Database.ExecuteAsync(
            $"""
            CREATE FUNCTION break_it() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'broken on purpose'; END $$;
            CREATE TRIGGER break_it AFTER {operation} ON {table} FOR EACH ROW EXECUTE FUNCTION break_it();
            """);

        Assert.Equal(HttpStatusCode.InternalServerError, (await Owner.DraftActionAsync(draft, "publish")).Status);

        await _shop.Database.ExecuteAsync("DROP FUNCTION break_it() CASCADE");
        Assert.Null(await FindTypeAsync("comic"));
        Assert.Equal((2, entries), ((await GetConfigurationAsync()).Version, await _shop.CountAsync("audit_entries")));
        Assert.Equal(HttpStatusCode.OK, (await Owner.DraftActionAsync(draft, "publish")).Status);
    }

    [Fact]
    public async Task Every_decision_and_price_change_is_in_the_audit_log()
    {
        var draft = await Owner.CreateDraftAsync(Comic());
        var edited = (await Owner.EditDraftAsync(draft, Comic("Manga"))).Read<DraftResponse>();
        await Owner.DraftActionAsync(edited, "approve");
        await Owner.DraftActionAsync(edited, "publish");
        await Owner.RollBackAsync(2, 3);
        var discarded = await Owner.CreateDraftAsync();
        await Owner.DraftActionAsync(discarded, "discard");
        var book = await _shop.AddBookAsync();
        await _shop.ChangePriceAsync(book, 90_000);
        await _shop.ChangePriceAsync(book, 90_000);

        var log = await _shop.GetAsync<List<AuditEntryResponse>>("/api/audit-log");

        Assert.Equal(
            ["price.changed", "draft.discarded", "draft.created", "configuration.rolled-back", "configuration.published", "draft.approved", "draft.edited", "draft.created"],
            log.Take(8).Select(e => e.Action));
        Assert.All(log, e => Assert.Equal(("Human", ShopFactory.OwnerEmail), (e.Actor.Type, e.Actor.Name)));
        var price = await GetValuesAsync(log[0].Id);
        Assert.Equal(("80000", "90000"), (price.Before!["price"]!.GetValue<string>(), price.After!["price"]!.GetValue<string>()));
        Assert.Equal("Manga", (await GetValuesAsync(log[4].Id)).After![0]!["value"]!["name"]!.GetValue<string>());
        Assert.False(log[5].HasValues);
        Assert.DoesNotContain(ShopFactory.OwnerPassword, await _shop.Database.QueryAsync<string>("SELECT string_agg(e::text, '') FROM audit_entries e"));
    }

    [Theory]
    [InlineData("UPDATE configuration_versions SET number = number")]
    [InlineData("DELETE FROM configuration_versions")]
    [InlineData("UPDATE audit_entries SET id = id")]
    [InlineData("DELETE FROM audit_entries")]
    [InlineData("DELETE FROM configuration_drafts")]
    [InlineData("DELETE FROM product_types")]
    public async Task History_cannot_be_changed(string sql)
    {
        var error = await Assert.ThrowsAsync<PostgresException>(() => _shop.Database.ExecuteAsync(sql));
        Assert.Contains("not allowed", error.MessageText);
    }

    private static Change Comic(string name = "Comic") => new("productTypes", "comic", new
    {
        name,
        attributes = new object[]
        {
            new { key = "pages", name = "Pages", kind = "Number" },
            new { key = "cover", name = "Cover", kind = "Choice", required = true, choices = new[] { "Hard", "Soft" } },
        },
    });

    private static Change Type(string key, string name, string kind = "Text") =>
        new("productTypes", key, new { name, attributes = new[] { new { key = "x", name = "X", kind } } });

    private static object Product(Guid typeId) => new
    {
        productTypeId = typeId, name = "Tintin", sku = $"C-{Guid.NewGuid():N}", price = 10_000, attributes = new { pages = 62, cover = "Hard" },
    };

    private async Task<ProductTypeResponse?> FindTypeAsync(string key) =>
        (await _shop.GetAsync<List<ProductTypeResponse>>("/api/product-types")).SingleOrDefault(t => t.Key == key);

    private Task<AuditValuesResponse> GetValuesAsync(long id) => _shop.GetAsync<AuditValuesResponse>($"/api/audit-log/{id}/values");

    private Task<ConfigurationResponse> GetConfigurationAsync() => _shop.GetAsync<ConfigurationResponse>("/api/configuration");
}
