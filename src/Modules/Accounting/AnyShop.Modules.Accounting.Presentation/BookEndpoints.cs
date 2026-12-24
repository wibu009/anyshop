using AnyShop.Common.Application.Idempotency;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Presentation.Endpoints;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Accounting.Application.Books;
using AnyShop.Modules.Accounting.Application.Expenses;
using AnyShop.Modules.Accounting.Application.Money;
using AnyShop.Modules.Accounting.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AnyShop.Modules.Accounting.Presentation;

internal sealed class BookEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/books/packs", async (IQueryHandler<GetBookPacksQuery, BookPacksResponse> handler, CancellationToken ct) => (await handler.HandleAsync(new GetBookPacksQuery(), ct)).ToOk());
        api.MapGet("/books", async (string? pack, DateOnly? from, DateOnly? to, IQueryHandler<GetBooksQuery, BooksResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetBooksQuery(pack, from, to), ct)).ToOk());
        api.MapPost("/books/file", async (DownloadBooksCommand command, ICommandHandler<DownloadBooksCommand, BookFile> handler, CancellationToken ct) =>
        {
            var file = await handler.HandleAsync(command, ct);
            return file.IsSuccess ? Results.File(file.Value.Content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file.Value.Name) : ApiResults.Problem(file.Error);
        });
        api.MapGet("/books/periods", async (IQueryHandler<GetPeriodsQuery, IReadOnlyList<PeriodResponse>> handler, CancellationToken ct) => (await handler.HandleAsync(new GetPeriodsQuery(), ct)).ToOk());
        api.MapPost("/books/periods", async (ClosePeriodCommand command, ICommandHandler<ClosePeriodCommand, Guid> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToNoContent());
        api.MapPost("/books/periods/{id:guid}/open", async (Guid id, ReasonBody body, ICommandHandler<OpenPeriodCommand, Guid> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new OpenPeriodCommand(id, body.Reason), ct)).ToNoContent());
        api.MapGet("/money", async (DateOnly? from, DateOnly? to, IQueryHandler<GetMoneyQuery, MoneyResponse> handler, CancellationToken ct) => (await handler.HandleAsync(new GetMoneyQuery(from, to), ct)).ToOk());
        api.MapGet("/money/drawers", async (IQueryHandler<GetDrawersQuery, IReadOnlyList<OpenDrawer>> handler, CancellationToken ct) => (await handler.HandleAsync(new GetDrawersQuery(), ct)).ToOk());
        api.MapPost("/money/moves", async (MoveMoneyCommand command, ICommandHandler<MoveMoneyCommand, SaveOutcome> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToNoContent());
        api.MapPost("/money/moves/{id:guid}/reverse", async (Guid id, ReverseBody body, ICommandHandler<ReverseMoveCommand, SaveOutcome> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ReverseMoveCommand(body.Id, id, body.Reason, body.CashShiftId), ct)).ToNoContent());
        api.MapGet("/expenses", async (DateOnly? from, DateOnly? to, IQueryHandler<GetExpensesQuery, ExpensesResponse> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetExpensesQuery(from, to), ct)).ToOk());
        api.MapPost("/expenses", async (WriteExpenseCommand command, ICommandHandler<WriteExpenseCommand, SaveOutcome> handler, CancellationToken ct) => (await handler.HandleAsync(command, ct)).ToNoContent());
        api.MapPost("/expenses/{id:guid}/reverse", async (Guid id, ReverseBody body, ICommandHandler<ReverseExpenseCommand, SaveOutcome> handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ReverseExpenseCommand(body.Id, id, body.Reason, body.CashShiftId), ct)).ToNoContent());
    }

    private sealed record ReasonBody(string? Reason);

    /// <param name="Id">Of the new entry.</param>
    private sealed record ReverseBody(Guid Id, string? Reason, Guid? CashShiftId = null);
}
