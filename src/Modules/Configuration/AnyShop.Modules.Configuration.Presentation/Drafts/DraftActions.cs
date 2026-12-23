using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain.Results;
using AnyShop.Common.Presentation.Results;
using AnyShop.Modules.Configuration.Application.Drafts.GetDraft;
using Microsoft.AspNetCore.Http;

namespace AnyShop.Modules.Configuration.Presentation.Drafts;

internal sealed record RevisionRequest(int Revision);

internal static class DraftActions
{
    /// <summary>Answers a draft command with the draft as it is afterwards.</summary>
    public static async Task<IResult> ToDraftAsync(
        this Task<Result<Guid>> command, IQueryHandler<GetDraftQuery, DraftResponse> drafts, CancellationToken ct)
    {
        var id = await command;
        return id.IsSuccess ? (await drafts.HandleAsync(new GetDraftQuery(id.Value), ct)).ToOk() : ApiResults.Problem(id.Error);
    }
}
