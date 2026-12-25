using System.Security.Cryptography;
using AnyShop.Common.Application.Access;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Catalog.Contracts;
using AnyShop.Modules.Catalog.Domain.Products;
using AnyShop.Modules.Identity.Contracts;

namespace AnyShop.Modules.Catalog.Application.Import;

/// <summary>Shows what a file would do. Nothing is saved.</summary>
/// <param name="File">An xlsx file, or text with commas, semicolons or tabs.</param>
/// <param name="Columns">What each column means, by its position. Without it, the server guesses.</param>
/// <param name="ProductTypeId">For lines that do not name one.</param>
/// <param name="LocationId">Where the opening stock is. Without it, the stock in the file does not count.</param>
[Requires(Permission.ManageProducts)]
public sealed record PreviewImportQuery(byte[]? File, Dictionary<int, string>? Columns, Guid? ProductTypeId, Guid? LocationId) : IQuery<ImportPreview>;

/// <summary>Does what the preview showed, completely or not at all.</summary>
/// <param name="Id">Chosen by the client, so it can repeat the command safely (rule 5.9).</param>
/// <param name="Expected">The fingerprint of the preview that the person looked at.</param>
[Requires(Permission.ManageProducts)]
[PausedInEmergency]
public sealed record ImportProductsCommand(Guid Id, byte[]? File, string? FileName, Dictionary<int, string>? Columns, Guid? ProductTypeId, Guid? LocationId, string? Expected)
    : ICommand<ImportResponse>, ITransactionalCommand
{
    string ITransactionalCommand.LockKey => "product-import";
}

public sealed record ImportResponse(int NewProducts, int NewVariants, int Changes);

/// <param name="Columns">What the server understood. A person can correct it.</param>
/// <param name="ProblemCount">All of them. The list only has the first ones.</param>
/// <param name="SkippedStock">Lines whose stock does not count, because the product is there already.</param>
/// <param name="Fingerprint">Stands for everything that would happen.</param>
public sealed record ImportPreview(
    IReadOnlyList<ImportColumn> Columns, int Lines, int NewProducts, int NewVariants, int Changes, int Unchanged, int StockLines, int SkippedStock,
    IReadOnlyList<string> NewCategories, int ProblemCount, IReadOnlyList<ImportProblem> Problems, int EffectCount, IReadOnlyList<ImportEffect> Effects, string Fingerprint);

/// <param name="Field">One of <see cref="ImportFields"/>.</param>
/// <param name="Example">The first value, so people see what the column has.</param>
public sealed record ImportColumn(int Index, string Heading, string Field, string? Example);

/// <param name="Line">As the spreadsheet counts them.</param>
public sealed record ImportProblem(int Line, string? Heading, string Message);

/// <param name="What">NewProduct, NewVariant, Name, Price, Barcode, Category, Description, Online, Stock, or the name of an attribute.</param>
/// <param name="IsOwn">The name of an attribute, which nobody translates.</param>
public sealed record ImportEffect(int Line, string Sku, string Name, string What, string? Before, string? After, bool IsOwn = false);

internal sealed class PreviewImportQueryHandler(ProductImporter importer) : IQueryHandler<PreviewImportQuery, ImportPreview>
{
    public async Task<Result<ImportPreview>> HandleAsync(PreviewImportQuery query, CancellationToken ct)
    {
        var plan = await importer.PlanAsync(query.File, query.Columns, query.ProductTypeId, query.LocationId is not null, isLocked: false, ct);
        return plan.IsSuccess ? plan.Value.ToPreview() : plan.Error;
    }
}

internal sealed class ImportProductsCommandHandler(
    ProductImporter importer, IProductRepository products, IProductImportRepository imports, IOpeningStock stock, IUnitOfWork unitOfWork, ICurrentAccess access, IAuditLog audit, TimeProvider clock)
    : ICommandHandler<ImportProductsCommand, ImportResponse>
{
    private static readonly Error HasProblems = Error.Conflict("import_problems", "The file has mistakes. Correct them first, then nothing is imported by half.");
    private static readonly Error Changed = Error.Conflict("import_changed", "Somebody changed products since you looked at the preview. Look at it again.");
    private static readonly Error Taken = Error.Conflict("import_changed", "Somebody used one of these SKUs or barcodes just now. Look at the preview again.");
    private static readonly Error NoStock = Error.Forbidden("Your role may not receive goods, so it cannot import stock. Import the products without it.");

    public async Task<Result<ImportResponse>> HandleAsync(ImportProductsCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        RequestFingerprint.CheckId(checks, command.Id);
        var fileName = checks.OptionalText(command.FileName, "fileName", "The name of the file", 200) ?? "";
        if (checks.Error is { } error)
        {
            return error;
        }

        var fingerprint = RequestFingerprint.Of(new
        {
            File = Convert.ToHexStringLower(SHA256.HashData(command.File ?? [])), Columns = command.Columns?.OrderBy(c => c.Key).Select(c => $"{c.Key}={c.Value}"), command.ProductTypeId, command.LocationId,
        });
        // The answer to the first try got lost. By now, the file changes nothing any more.
        if (await imports.FindAsync(command.Id, ct) is { } done)
        {
            return done.Fingerprint == fingerprint ? new ImportResponse(done.NewProducts, done.NewVariants, done.Changes) : RequestFingerprint.Reused;
        }

        var planned = await importer.PlanAsync(command.File, command.Columns, command.ProductTypeId, command.LocationId is not null, isLocked: true, ct);
        if (!planned.IsSuccess)
        {
            return planned.Error;
        }

        var plan = planned.Value;
        if (plan.Problems.Count > 0)
        {
            return HasProblems;
        }

        if (plan.ToPreview() is var preview && preview.Fingerprint != command.Expected)
        {
            return Changed;
        }

        if (plan.Stock.Count > 0 && !access.Get().Has(Permission.ReceiveGoods))
        {
            return NoStock;
        }

        foreach (var product in plan.NewProducts)
        {
            products.Add(product);
        }

        foreach (var (sku, id, before, after) in plan.Prices)
        {
            audit.Record(new AuditEvent("price.changed", "Variant", id.ToString(), $"Changed the price of {sku} from {DecimalText.Format(before)} to {DecimalText.Format(after)}")
            {
                Before = new { Price = before }, After = new { Price = after },
            });
        }

        imports.Add(ProductImport.Create(command.Id, fileName, preview.NewProducts, preview.NewVariants, preview.Changes, fingerprint, access.Get().Actor, clock.GetUtcNow()));
        audit.Record(new AuditEvent("products.imported", "Products", command.Id.ToString(), $"Imported products from the file \"{fileName}\"")
        {
            After = new { preview.NewProducts, preview.NewVariants, preview.Changes },
        });
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            if (plan.MovedBarcodes.Count > 0)
            {
                // Whoever had them has another one or none by now.
                foreach (var (variant, barcode) in plan.MovedBarcodes)
                {
                    variant.ChangeBarcode(barcode);
                }

                await unitOfWork.SaveChangesAsync(ct);
            }
        }
        catch (UniqueConstraintException e) when (e.Constraint is UniqueConstraints.Sku or UniqueConstraints.Barcode)
        {
            return Taken;
        }

        if (plan.Stock.Count > 0)
        {
            var received = await stock.ReceiveAsync(command.Id, command.LocationId!.Value, plan.Stock, ct);
            if (!received.IsSuccess)
            {
                return received.Error;
            }
        }

        return new ImportResponse(preview.NewProducts, preview.NewVariants, preview.Changes);
    }
}
