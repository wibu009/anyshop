using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Configuration.Domain;
using AnyShop.Modules.Configuration.Domain.Drafts;
using AnyShop.Modules.Configuration.Domain.Versions;
using AnyShop.Modules.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Configuration.Application.Drafts.GetDraft;

internal sealed class GetDraftQueryHandler(IReadDb db, ConfigurationEngine engine, IActorNames actorNames)
    : IQueryHandler<GetDraftQuery, DraftResponse>
{
    public async Task<Result<DraftResponse>> HandleAsync(GetDraftQuery query, CancellationToken ct)
    {
        var draft = await db.Query<Draft>().SingleOrDefaultAsync(d => d.Id == query.Id, ct);
        if (draft is null)
        {
            return ConfigurationErrors.DraftNotFound;
        }

        var current = await db.Query<ConfigurationVersion>().OrderByDescending(v => v.Number).FirstAsync(ct);
        IReadOnlyList<DifferenceResponse> preview = [];
        IReadOnlyList<ConfigurationProblem> problems = [];
        if (draft.Status == DraftStatus.Open)
        {
            var candidate = current.Snapshot.With(draft.Changes);
            preview = await engine.DescribeAsync(current.Snapshot, candidate, isPending: true, ct);
            problems = await engine.ValidateAsync(candidate, ct);
        }

        var publishedVersion = await db.Query<ConfigurationVersion>().Where(v => v.DraftId == draft.Id)
            .Select(v => (int?)v.Number).SingleOrDefaultAsync(ct);
        var approver = draft.ApprovedById is { } id ? new Actor(ActorType.Human, id, OnBehalfOfId: null) : null;
        var names = await actorNames.LoadAsync(approver is null ? [draft.CreatedBy, draft.UpdatedBy] : [draft.CreatedBy, draft.UpdatedBy, approver], ct);
        return new DraftResponse(draft.Id, draft.Title, draft.Status.ToString(), draft.Revision, draft.BaseVersion, current.Number,
            draft.Status == DraftStatus.Open && draft.BaseVersion != current.Number,
            [.. draft.Changes.Select(c => new ChangeResponse(c.Section, c.Key, c.Value))], preview, problems,
            approver is null ? null : new ApprovalResponse(names[approver], draft.ApprovedAt!.Value), publishedVersion,
            names[draft.CreatedBy], draft.CreatedAt, names[draft.UpdatedBy], draft.UpdatedAt);
    }
}
