using System.Linq.Expressions;
using System.Reflection;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Messaging;
using AnyShop.Modules.Catalog.Infrastructure;
using NetArchTest.Rules;
using ArchResult = NetArchTest.Rules.TestResult;

namespace AnyShop.ArchitectureTests;

/// <summary>
/// Most rules in docs/ARCHITECTURE.md are enforced by project references: code that breaks them does not
/// compile. These tests guard the references themselves, and the rules that references cannot express.
/// </summary>
public sealed class LayerTests
{
    private const string EntityFramework = "Microsoft.EntityFrameworkCore";
    private const string AspNetCore = "Microsoft.AspNetCore";
    private static readonly string[] ModuleNames = ["Accounting", "Catalog", "Configuration", "Identity", "Inventory", "Orders", "Payments", "Storefront"];
    private static readonly Assembly[] Assemblies = LoadAssemblies();

    public static TheoryData<string> Projects(string layer) =>
        [.. Assemblies.Select(a => a.GetName().Name!).Where(name => name.EndsWith($".{layer}", StringComparison.Ordinal))];

    [Theory]
    [MemberData(nameof(Projects), "Domain")]
    public void Domain_depends_on_no_framework_and_no_other_layer(string project) =>
        AssertNoDependency(project, [EntityFramework, AspNetCore, "Npgsql", "Microsoft.Extensions",
            "AnyShop.Common.Application", "AnyShop.Common.Infrastructure", "AnyShop.Common.Presentation",
            .. ModuleNames.SelectMany(m => LayersOf(m, "Contracts", "Application", "Infrastructure", "Presentation"))]);

    [Theory]
    [MemberData(nameof(Projects), "Contracts")]
    public void Contracts_do_not_reveal_how_the_module_works(string project) =>
        AssertNoDependency(project, [EntityFramework, AspNetCore, .. LayersOf(ModuleOf(project), "Domain", "Application", "Infrastructure", "Presentation")]);

    /// <summary>
    /// A module can only move to its own process later if its contracts carry plain data. A query or a function
    /// cannot travel over a network.
    /// </summary>
    [Theory]
    [MemberData(nameof(Projects), "Contracts")]
    public void Contracts_exchange_only_data(string project)
    {
        var exchanged = Assemblies.Single(a => a.GetName().Name == project).GetTypes().Where(t => t.IsInterface)
            .SelectMany(t => t.GetMethods()).SelectMany(m => m.GetParameters().Select(p => p.ParameterType).Append(m.ReturnType))
            .SelectMany(Parts);
        Assert.DoesNotContain(exchanged, t => t.IsAssignableTo(typeof(Delegate)) || t.IsAssignableTo(typeof(IQueryable)) || t.IsAssignableTo(typeof(Expression)));

        static IEnumerable<Type> Parts(Type type) => type.GetGenericArguments().SelectMany(Parts).Append(type);
    }

    [Theory]
    [MemberData(nameof(Projects), "Application")]
    public void Application_knows_no_HTTP_no_PostgreSQL_and_no_raw_SQL(string project) =>
        AssertNoDependency(project, AspNetCore, "Npgsql", "AnyShop.Common.Infrastructure", "AnyShop.Common.Presentation",
            $"{EntityFramework}.RelationalDatabaseFacadeExtensions", $"{EntityFramework}.RelationalQueryableExtensions");

    [Theory]
    [MemberData(nameof(Projects), "Presentation")]
    public void Presentation_only_translates_HTTP(string project) =>
        AssertNoDependency(project, [EntityFramework, "Npgsql", "AnyShop.Common.Infrastructure", "AnyShop.Common.Application.Data",
            .. project.StartsWith("AnyShop.Modules", StringComparison.Ordinal) ? LayersOf(ModuleOf(project), "Domain", "Infrastructure") : []]);

    [Fact]
    public void Modules_use_each_other_only_through_contracts()
    {
        foreach (var assembly in Assemblies.Where(a => a.GetName().Name!.StartsWith("AnyShop.Modules", StringComparison.Ordinal)))
        {
            var project = assembly.GetName().Name!;
            var others = ModuleNames.Where(m => m != ModuleOf(project))
                .SelectMany(m => LayersOf(m, "Domain", "Application", "Infrastructure", "Presentation"));
            AssertNoDependency(project, [.. others]);
        }
    }

    /// <summary>A command that forgets to say who may run it would be open to everyone with an account.</summary>
    [Fact]
    public void Every_command_and_query_says_who_may_use_it()
    {
        var requests = Assemblies.SelectMany(a => a.GetTypes()).Where(t => t is { IsClass: true, IsAbstract: false } && t.GetInterfaces().Any(i =>
            i.IsGenericType && (i.GetGenericTypeDefinition() == typeof(ICommand<>) || i.GetGenericTypeDefinition() == typeof(IQuery<>)))).ToList();
        Assert.True(requests.Count > 60);
        Assert.Empty(requests.Where(t => t.GetCustomAttribute<AccessAttribute>() is null).Select(t => t.Name));

        // Only these work without signing in.
        Assert.Equal([
                "AnswerRepairCommand", "AskForSignInCodeCommand", "CancelByCustomerCommand", "CancelChangeByLinkCommand", "CheckPaymentCommand",
                "ClaimOrderCommand", "FindTrackingCommand", "FinishPasskeySignInCommand", "GetFrontPageQuery", "GetFrontQuery", "GetGoesWithQuery",
                "GetGuestAnswersQuery", "GetKindsQuery", "GetMediaContentQuery", "GetPageHeadQuery", "GetPlacesQuery", "GetReviewsQuery",
                "GetShopAccountQuery", "GetShopCategoriesQuery", "GetShopProductQuery", "GetShopProductsQuery", "GetSiteMapQuery", "GetTableMenuQuery",
                "MakeConnectCodeCommand", "OpenOwnOrderCommand", "OpenSharedDraftQuery", "PayOnlineCommand", "PlaceOrderCommand", "QuoteCartQuery",
                "ReceiveCarrierEventCommand", "ReceiveCarrierMessageCommand", "ReceiveGatewayMessageCommand", "RemoveShopAccountCommand",
                "RemoveShopAddressCommand", "SaveShopAddressCommand", "SaveShopProfileCommand", "SaveWishesCommand", "SendGuestRequestCommand",
                "ShowDoorCommand", "SignInCommand", "SignInWithCodeCommand", "SignOutCommand", "SignOutOfShopCommand", "StartPasskeySignInCommand",
                "TrackOrderQuery", "TrackRepairQuery", "WhereIsItQuery", "WriteReviewCommand",
            ],
            requests.Where(t => t.GetCustomAttribute<PublicAttribute>() is not null).Select(t => t.Name).Order());
    }

    /// <summary>
    /// A change that is sensitive enough for a confirmation is also something for a thief. So it waits while the shop is stopped,
    /// except for what the owner needs to throw the thief out.
    /// </summary>
    [Fact]
    public void Every_sensitive_command_waits_while_the_shop_is_stopped()
    {
        var sensitive = Assemblies.SelectMany(a => a.GetTypes()).Where(t => t.GetCustomAttribute<ConfirmedAttribute>() is not null);
        Assert.Equal(["AddAuthenticatorCommand", "AddPasskeyCommand", "ChangePasswordCommand", "ChangeRefundLimitCommand", "ChangeStaffCommand", "DisconnectInvoicesCommand", "DisconnectMarketplaceCommand", "RemoveAuthenticatorCommand",
                "RemoveCarrierCommand", "RemoveDesignerCommand", "RemovePasskeyCommand", "ResetStaffSignInCommand", "ResumeShopCommand", "SaveRoleCommand", "StartAddingPasskeyCommand", "StartAuthenticatorCommand"],
            sensitive.Where(t => t.GetCustomAttribute<PausedInEmergencyAttribute>() is null).Select(t => t.Name).Order(StringComparer.Ordinal));

        // These ask for no confirmation and still move money, prices or data. A new one belongs here too, or into docs/SECURITY.md.
        Assert.Equal([
                "ApproveDraftCommand", "CancelTabLineCommand", "ChangePriceCommand", "ChangeUnitPriceCommand",
                "CloseLocationCommand", "CorrectPointsCommand", "DecideRefundCommand", "DownloadBooksCommand", "ExchangeGoodsCommand",
                "ImportProductsCommand", "MoveMoneyCommand", "OpenMarketplaceCommand", "OpenPeriodCommand", "PayBackCommand", "PayOutGiftCardCommand",
                "PublishDraftCommand", "RefundOnlineCommand", "RemoveCustomerGroupCommand", "ReplaceGiftCardCommand",
                "ReplaceInvoiceCommand", "RequestRefundCommand", "ReturnGoodsCommand", "ReverseExpenseCommand", "ReverseMoveCommand", "RollBackCommand",
                "SaveCustomerGroupCommand", "SaveLocationCommand", "SavePricesCommand", "SellOnlineFromCommand", "UseCarrierForCheckoutCommand",
                "WriteExpenseCommand",
            ],
            Assemblies.SelectMany(a => a.GetTypes()).Where(t => t.GetCustomAttribute<PausedInEmergencyAttribute>() is not null && t.GetCustomAttribute<ConfirmedAttribute>() is null)
                .Select(t => t.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Handlers_repositories_and_endpoints_are_internal_and_sealed()
    {
        string[] roles = ["Handler", "Repository", "Endpoint", "Validator"];
        var visible = Assemblies.SelectMany(a => a.GetTypes())
            .Where(t => t.IsClass && roles.Any(role => t.Name.EndsWith(role, StringComparison.Ordinal)) && (t.IsPublic || !t.IsSealed));
        Assert.Empty(visible);
    }

    private static string ModuleOf(string project) => project.Split('.')[2];

    private static IEnumerable<string> LayersOf(string module, params string[] layers) =>
        layers.Select(layer => $"AnyShop.Modules.{module}.{layer}");

    private static void AssertNoDependency(string project, params string[] forbidden) =>
        AssertSuccessful(project, Types.InAssembly(Assemblies.Single(a => a.GetName().Name == project))
            .Should().NotHaveDependencyOnAny(forbidden).GetResult());

    private static void AssertSuccessful(string what, ArchResult result) =>
        Assert.True(result.IsSuccessful, $"{what}: these types break the rule: {string.Join(", ", result.FailingTypeNames ?? [])}");

    private static Assembly[] LoadAssemblies()
    {
        var folder = Path.GetDirectoryName(typeof(CatalogModule).Assembly.Location)!;
        return
        [
            .. Directory.GetFiles(folder, "AnyShop.Common.*.dll").Concat(Directory.GetFiles(folder, "AnyShop.Modules.*.dll"))
                .Order(StringComparer.Ordinal).Select(Assembly.LoadFrom),
        ];
    }
}
