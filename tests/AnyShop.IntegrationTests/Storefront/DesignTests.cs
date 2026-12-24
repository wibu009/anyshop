using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using AnyShop.Common.Application.Access;
using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Configuration.Application.Drafts.GetDraft;
using AnyShop.Modules.Configuration.Application.Presets;
using AnyShop.Modules.Configuration.Application.Presets.GetPresets;
using AnyShop.Modules.Storefront.Application.Design.GetDesignFields;
using AnyShop.Modules.Storefront.Application.Front;
using AnyShop.Modules.Storefront.Application.Front.PreviewFront;
using AnyShop.Modules.Storefront.Application.Media;

namespace AnyShop.IntegrationTests.Storefront;

/// <summary>Pictures, the theme and pages, which all go through a draft (docs/CUSTOMIZATION.md).</summary>
public sealed class DesignTests(Shop shop) : IClassFixture<Shop>
{
    [Fact]
    public async Task Pictures_are_recognized_by_their_content_and_served_so_that_they_cannot_run()
    {
        var first = (await shop.UploadAsync(Png(3, 2), "A red dot")).Read<MediaResponse>();
        Assert.Equal((3, 2, "A red dot"), (first.Width, first.Height, first.Description));
        Assert.Equal(first.Id, (await shop.UploadAsync(Png(3, 2))).Read<MediaResponse>().Id);

        using var picture = await shop.Factory.CreateBrowser().GetAsync($"/api/web-shop/media/{first.Id}");
        Assert.Equal(("image/png", "nosniff", "default-src 'none'; sandbox"), (picture.Content.Headers.ContentType!.MediaType,
            picture.Headers.GetValues("X-Content-Type-Options").Single(), picture.Headers.GetValues("Content-Security-Policy").Single()));
        Assert.Equal(TimeSpan.FromDays(1), picture.Headers.CacheControl!.MaxAge);
        Assert.Equal(Png(3, 2), await picture.Content.ReadAsByteArrayAsync());

        foreach (var (name, bytes) in new Dictionary<string, byte[]>
        {
            ["svg"] = "<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>"u8.ToArray(), ["html"] = "<html>"u8.ToArray(), ["empty"] = [],
            ["cut"] = Png()[..12], ["huge"] = Png(20_000, 20_000), ["jpeg without size"] = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0, 0, 0, 0, 0],
        })
        {
            Assert.True((await shop.UploadAsync(bytes)).Status == HttpStatusCode.BadRequest, name);
        }

        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => shop.Database.ExecuteAsync("UPDATE media_contents SET bytes = ''"));
        var stranger = await shop.AddStaffAsync([Permission.Sell]);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.Client.SendAsync(HttpMethod.Get, "/api/media")).Status);

        // Deleting is for good, but the same picture can be added again on purpose.
        Task<HttpResponseMessage> ShowAsync() => shop.Factory.CreateBrowser().GetAsync($"/api/web-shop/media/{first.Id}");
        Assert.Equal(HttpStatusCode.OK, (await shop.Owner.SendAsync(HttpMethod.Post, $"/api/media/{first.Id}/delete")).Status);
        Assert.Equal((HttpStatusCode.NotFound, 0), ((await ShowAsync()).StatusCode, await shop.CountAsync("media_contents", $"id = '{first.Id}'")));
        Assert.Equal(first.Id, (await shop.UploadAsync(Png(3, 2), "Again")).Read<MediaResponse>().Id);
        Assert.Equal(HttpStatusCode.OK, (await ShowAsync()).StatusCode);
    }

    [Theory]
    [InlineData("theme", "theme", """{"accent":"red"}""", "a color such as")]
    [InlineData("theme", "theme", """{"accent":"#FFFFFF"}""", "a color such as")]
    [InlineData("theme", "theme", """{"radius":99}""", "from 0 to 32")]
    [InlineData("theme", "theme", """{"radius":"6"}""", "from 0 to 32")]
    [InlineData("theme", "theme", """{"css":"x"}""", "no field")]
    [InlineData("theme", "other", "{}", "only one theme")]
    [InlineData("theme", "theme", """{"logo":"5e1b0c1e-0000-4000-8000-000000000000"}""", "not in the media library")]
    [InlineData("pages", "p", """{"title":"P"}""", "list of at most 40 blocks")]
    [InlineData("pages", "p", """{"title":" ","blocks":[]}""", "needs a title")]
    [InlineData("pages", "cart", """{"title":"P","blocks":[]}""", "uses the address")]
    [InlineData("pages", "p", """{"title":"P","blocks":[{"type":"html","html":"<b>"}]}""", "Block 1 must have one of these types")]
    [InlineData("pages", "p", """{"title":"P","blocks":["x"]}""", "Block 1 must have one of these types")]
    [InlineData("pages", "p", """{"title":"P","blocks":[{"type":"hero","link":"javascript:alert(1)"}]}""", "Leads to")]
    [InlineData("pages", "p", """{"title":"P","blocks":[{"type":"hero","link":"//evil.example"}]}""", "Leads to")]
    [InlineData("pages", "p", """{"title":"P","blocks":[{"type":"hero","link":"/\\evil.example"}]}""", "Leads to")]
    [InlineData("pages", "p", """{"title":"P","blocks":[{"type":"video","video":"https://evil.example/watch?v=abcdefgh"}]}""", "YouTube or Vimeo")]
    [InlineData("pages", "p", """{"title":"P","blocks":[{"type":"points","items":[{"icon":"check"},{"icon":"skull"}]}]}""", "Sign")]
    [InlineData("pages", "p", """{"title":"P","blocks":[{"type":"picture","image":"5e1b0c1e-0000-4000-8000-000000000000"}]}""", "not in the media library")]
    public async Task What_a_theme_or_page_cannot_be_is_a_problem_in_the_draft(string section, string key, string value, string message)
    {
        var draft = await shop.Owner.CreateDraftAsync(new Change(section, key, JsonNode.Parse(value)));
        Assert.Contains(draft.Problems, p => p.Message.Contains(message));
        Assert.Equal(HttpStatusCode.Conflict, (await shop.Owner.DraftActionAsync(draft, "approve")).Status);
        // A broken draft can still be looked at.
        Assert.Equal(HttpStatusCode.OK, (await shop.Owner.SendAsync(HttpMethod.Get, $"/api/design/drafts/{draft.Id}")).Status);
    }

    [Fact]
    public async Task A_page_is_seen_as_a_draft_first_and_by_everyone_after_publishing()
    {
        await using var own = await Shop.StartAsync();
        await own.OpenWebShopAsync(withBankAccount: false);
        var picture = (await own.UploadAsync(Png(), "Our shop")).Read<MediaResponse>().Id;
        var draft = await own.Owner.CreateDraftAsync(
            new Change("pages", "home", new { title = "Start", inMenu = false, blocks = new object[] { new { type = "hero", title = "Hello", image = picture } } }),
            new Change("pages", "about", new { title = "About <b>us</b>", position = 1, blocks = Array.Empty<object>() }),
            new Change("theme", "theme", new { accent = "#123456", muted = "#cccccc" }));
        Assert.Empty(draft.Problems);
        Assert.Contains(draft.Preview, d => d.Lines.Any(l => l.After?.Contains("Title: Hello") == true));
        Assert.Contains(draft.Preview.SelectMany(d => d.Warnings), w => w.Contains("\"Quiet text\" is hard to read on \"Page\""));

        var preview = (await own.Owner.SendAsync(HttpMethod.Get, $"/api/design/drafts/{draft.Id}")).Read<FrontPreviewResponse>();
        Assert.Equal(("#123456", 2), (preview.Front.Theme["accent"]!.ToString(), preview.Pages.Count));
        var visitor = own.Factory.CreateBrowser();
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.SendAsync(HttpMethod.Get, "/api/web-shop/pages/home")).Status);

        await own.Owner.DraftActionAsync(draft, "approve");
        await own.Owner.DraftActionAsync(draft, "publish");
        var page = (await visitor.SendAsync(HttpMethod.Get, "/api/web-shop/pages/home")).Read<FrontPageResponse>();
        Assert.Equal(("Hello", "right", "Our shop"), (page.Page["blocks"]![0]!["title"]!.ToString(), page.Page["blocks"]![0]!["layout"]!.ToString(), page.Images.Single().Description));
        var front = (await visitor.SendAsync(HttpMethod.Get, "/api/web-shop")).Read<FrontResponse>();
        Assert.Equal(["about"], front.Pages.Where(p => p.InMenu).Select(p => p.Key));
        Assert.Equal(HttpStatusCode.NotFound, (await own.Owner.SendAsync(HttpMethod.Get, $"/api/design/drafts/{draft.Id}")).Status);

        // Back to before, like every other configuration.
        await own.Owner.RollBackAsync(toVersion: 3, currentVersion: 4);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.SendAsync(HttpMethod.Get, "/api/web-shop/pages/home")).Status);
    }

    /// <summary>A person who only chooses a ready look must get one that everyone can read.</summary>
    [Fact]
    public async Task Every_ready_look_and_shop_is_valid_readable_and_different()
    {
        var presets = await shop.GetAsync<List<PresetResponse>>("/api/configuration/presets");
        Assert.Equal((3, 20, 8), (presets.Count(p => p.Kind == PresetKind.Shop), presets.Count(p => p.Kind == PresetKind.Look), presets.Count(p => p is { Kind: PresetKind.Page, Home: not null })));
        foreach (var preset in presets)
        {
            var draft = (await shop.PostAsync($"/api/configuration/presets/{preset.Key}/draft", new { })).Read<DraftResponse>();
            Assert.True(draft.Problems.Count == 0, $"{preset.Key}: {string.Join(" ", draft.Problems.Select(p => p.Message))}");
            Assert.True(!draft.Preview.SelectMany(d => d.Warnings).Any(w => w.Contains("hard to read")), $"{preset.Key}: {string.Join(" ", draft.Preview.SelectMany(d => d.Warnings))}");
            await shop.Owner.DraftActionAsync(draft, "discard");
        }

        var themes = presets.Where(p => p.Kind == PresetKind.Look).Select(p => JsonNode.Parse(p.Theme!.Value.GetRawText())!).ToList();
        Assert.Equal(themes.Count, themes.Select(t => (t["accent"]!.ToString(), t["headingFont"]!.ToString())).Distinct().Count());
    }

    [Fact]
    public async Task The_screens_learn_from_the_server_what_can_be_designed()
    {
        var fields = await shop.GetAsync<DesignFieldsResponse>("/api/design/fields");
        Assert.True(fields.Theme.Count > 45 && fields.Blocks.Count >= 15);
        Assert.All(fields.Theme.Concat(fields.Page).Concat(fields.Blocks.SelectMany(b => b.Fields)), f => Assert.False(string.IsNullOrWhiteSpace(f.Name)));
        Assert.All(fields.Blocks, b => Assert.Equal(b.Fields.Count, b.Fields.Select(f => f.Key).Distinct().Count()));
        Assert.DoesNotContain(fields.Blocks.SelectMany(b => b.Fields), f => f.Key is "type" or "id");
    }

    /// <summary>The header of a PNG is enough to recognize it.</summary>
    internal static byte[] Png(int width = 1, int height = 1)
    {
        byte[] file = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, .. "IHDR"u8, .. new byte[8], 8, 6, 0, 0, 0];
        BinaryPrimitives.WriteInt32BigEndian(file.AsSpan(16), width);
        BinaryPrimitives.WriteInt32BigEndian(file.AsSpan(20), height);
        return file;
    }
}

internal static class MediaClient
{
    public static async Task<Reply> UploadAsync(this Shop shop, byte[] bytes, string description = "")
    {
        using var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        using var response = await shop.Owner.PostAsync($"/api/media?description={Uri.EscapeDataString(description)}", content);
        return new Reply(response.StatusCode, await response.Content.ReadAsStringAsync());
    }
}
