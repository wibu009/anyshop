using AnyShop.Common.Application.Access;
using System.Text.Encodings.Web;
using System.Text.Json;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Storefront.Application.Wishes;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.Modules.Storefront.Application.Designer;

/// <summary>
/// What the built-in designer can do: the same as a worker outside, through the same commands, limits and locks. Every
/// step has a scope of its own, like a request.
/// </summary>
/// <param name="said">Everything that the person wrote. Only addresses from there may be opened, so no text in a design makes the AI send something away.</param>
public sealed class DesignerTools(IServiceScopeFactory scopes, Guid workerId, Guid wishId, string said, Func<CancellationToken, Task<bool>> isStillMine)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Whether the AI said that it has finished.</summary>
    public bool IsDone { get; private set; }

    /// <summary>Nobody wants more from the AI: it is done, or somebody cancelled the wish, closed the draft or took the key away.</summary>
    public bool IsOver { get; private set; }

    public Task<string> ReadDesignAsync(CancellationToken ct) => AskAsync<GetDesignForWishQuery, DesignForWish>(new GetDesignForWishQuery(wishId), ct,
        d => new { d.Revision, d.Design, d.ProductTypes, d.Problems });

    public Task<string> ReadSchemaAsync(string section, IReadOnlyList<string>? blocks, CancellationToken ct) =>
        AskAsync<GetDesignSchemaQuery, DesignSchemas>(new GetDesignSchemaQuery(section, blocks ?? []), ct, s => s.Sections);

    public Task<string> ListPicturesAsync(CancellationToken ct) =>
        AskAsync<GetPicturesForDesignQuery, PicturesForDesign>(new GetPicturesForDesignQuery(null), ct, p => p.Pictures);

    public Task<string> AddPictureAsync(string address, string description, CancellationToken ct) => !said.Contains(address, StringComparison.Ordinal)
        ? Task.FromResult("Refused: you may only add pictures whose address is in the wish. Use those of the shop, or ask for an address in your answer.")
        : DoAsync<AddPictureForDesignCommand, PictureForDesign>(new AddPictureForDesignCommand(wishId, address, null, description), ct);

    public Task<string> EditAsync(int revision, List<ItemEdit> edits, CancellationToken ct) => DoAsync<EditDesignCommand, EditedDesign>(new EditDesignCommand(wishId, revision, edits), ct);

    public async Task<string> FinishAsync(string answer, CancellationToken ct)
    {
        var said = await DoAsync<FinishWishCommand, Guid>(new FinishWishCommand(wishId, answer), ct, done => IsDone = IsOver = done.IsSuccess);
        return IsDone ? "Finished." : said;
    }

    public async Task<string> DeclineAsync(string reason, CancellationToken ct)
    {
        var said = await DoAsync<DeclineWishCommand, Guid>(new DeclineWishCommand(wishId, reason), ct, done => IsDone = IsOver = done.IsSuccess);
        return IsDone ? "Declined." : said;
    }

    private Task<string> AskAsync<TQuery, T>(TQuery query, CancellationToken ct, Func<T, object> show) where TQuery : IQuery<T> =>
        InScopeAsync(services => services.GetRequiredService<IQueryHandler<TQuery, T>>().HandleAsync(query, ct), show, ct);

    private Task<string> DoAsync<TCommand, T>(TCommand command, CancellationToken ct, Action<Result<T>>? then = null) where TCommand : ICommand<T> =>
        InScopeAsync(services => services.GetRequiredService<ICommandHandler<TCommand, T>>().HandleAsync(command, ct), value => value!, ct, then);

    private async Task<string> InScopeAsync<T>(Func<IServiceProvider, Task<Result<T>>> work, Func<T, object> show, CancellationToken ct, Action<Result<T>>? then = null)
    {
        await using var scope = scopes.CreateAsyncScope();
        Result<T>? result = null;
        if (IsOver || !await isStillMine(ct)
            || !await scope.ServiceProvider.GetRequiredService<IBuiltInWorkers>().RunAsync(workerId, scope.ServiceProvider, async () => result = await work(scope.ServiceProvider), ct))
        {
            IsOver = true;
            return "Stop. Nobody needs this any more.";
        }

        then?.Invoke(result!);
        // The AI reads what is wrong and corrects itself.
        return result!.IsSuccess ? JsonSerializer.Serialize(show(result.Value), Json)
            : $"Refused: {string.Join(" ", [result.Error.Message, .. result.Error.Fields.Select(f => $"[{f.Key}: {f.Value}]")])}";
    }
}
