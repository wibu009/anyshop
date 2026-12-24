using System.Text.Json;
using System.Text.Json.Nodes;
using AnyShop.Common.Application;
using AnyShop.Common.Application.Data;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Storefront.Application.Design;
using AnyShop.Modules.Storefront.Application.Designer;
using AnyShop.Modules.Storefront.Application.Front;
using AnyShop.Modules.Storefront.Application.Media;
using AnyShop.Modules.Storefront.Domain.Media;
using AnyShop.Modules.Storefront.Domain.Wishes;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Storefront.Application.Wishes;

/// <summary>What a design worker may see and change.</summary>
internal static class DesignSections
{
    public static readonly IReadOnlyList<string> All = [ThemeSection.SectionName, PagesSection.SectionName, EventsSection.SectionName];
}

/// <summary>What is still wrong in the design of a draft.</summary>
internal sealed class DesignCheck(IConfigurationReader configuration, IEnumerable<IConfigurationSection> sections)
{
    public async Task<IReadOnlyList<string>> FindProblemsAsync(Guid draftId, CancellationToken ct)
    {
        var problems = new List<string>();
        foreach (var section in sections.Where(s => DesignSections.All.Contains(s.Name)))
        {
            if (await configuration.GetDraftItemsAsync(draftId, section.Name, ct) is { } items)
            {
                problems.AddRange((await section.ValidateAsync(items, ct)).Select(p => $"{section.Name} {p.Key}: {p.Message}"));
            }
        }

        return problems;
    }
}

internal sealed class TakeWishCommandHandler(IWishRepository wishes, DesignerAccounts accounts, IDraftEditor drafts, IReadDb db, IActorNames actorNames, ICurrentActor currentActor, TimeProvider clock)
    : ICommandHandler<TakeWishCommand, NextWish>
{
    public async Task<Result<NextWish>> HandleAsync(TakeWishCommand command, CancellationToken ct)
    {
        var (actor, now) = (currentActor.Get(), clock.GetUtcNow());
        var name = (await actorNames.LoadAsync([actor], ct))[actor].Name;
        foreach (var wish in await wishes.GetOpenAsync(ct))
        {
            if (await drafts.FindAsync(wish.DraftId, ct) is not { IsOpen: true })
            {
                // Somebody published or discarded the draft in the meantime.
                wish.Cancel(now);
                continue;
            }

            if (wish.EndIfOld(now))
            {
                continue;
            }

            // A worker that starts again goes on with its own wish.
            var isFree = wish.WorkerId == actor.Id || (wish.Status == WishStatus.Working ? now - wish.MovedAt > DesignWish.Patience : !await accounts.IsReservedAsync(wish, ct));
            if (isFree && wish.TryTake(actor.Id, name, now))
            {
                wishes.Add(WishStep.Create(wish.Id, $"{name} began", now));
                var earlier = await db.Query<DesignWish>().Where(w => w.DraftId == wish.DraftId && w.Status == WishStatus.Done).OrderByDescending(w => w.CreatedAt).Take(5)
                    .Select(w => new EarlierWish(w.Text, w.Answer)).ToListAsync(ct);
                earlier.Reverse();
                return new NextWish(new TakenWish(wish.Id, wish.Text, wish.Page, earlier));
            }
        }

        return new NextWish(null);
    }
}

internal sealed class GetDesignForWishQueryHandler(
    IReadDb db, IDraftEditor drafts, IConfigurationReader configuration, DesignCheck check, SharedDrafts shared, WebAddress web, ICurrentActor currentActor)
    : IQueryHandler<GetDesignForWishQuery, DesignForWish>
{
    public async Task<Result<DesignForWish>> HandleAsync(GetDesignForWishQuery query, CancellationToken ct)
    {
        var worker = currentActor.Get().Id;
        var wish = await db.Query<DesignWish>().SingleOrDefaultAsync(w => w.Id == query.WishId && w.Status == WishStatus.Working && w.WorkerId == worker, ct);
        if (wish is null || await drafts.FindAsync(wish.DraftId, ct) is not { IsOpen: true } draft)
        {
            return WishErrors.NotYours;
        }

        var design = new Dictionary<string, IReadOnlyDictionary<string, JsonObject>>();
        foreach (var section in DesignSections.All)
        {
            design[section] = await configuration.GetDraftItemsAsync(draft.Id, section, ct) ?? new Dictionary<string, JsonObject>();
        }

        return new DesignForWish(draft.Revision, shared.IsReady ? web.OfSharedDraft(shared.Share(draft.Id, wish.EventKey).Token, wish.EventKey is null ? wish.Page : DesignWish.StartPage) : null,
            shared.IsReady ? design[EventsSection.SectionName].Keys.ToDictionary(key => key, key => web.OfSharedDraft(shared.Share(draft.Id, key).Token)) : [], design,
            (await configuration.GetItemsAsync(EventsSection.ProductTypes, ct)).ToDictionary(t => t.Key, t => t.Value["name"]?.ToString() ?? t.Key), await check.FindProblemsAsync(draft.Id, ct));
    }
}

internal sealed class GetDesignSchemaQueryHandler(IEnumerable<IConfigurationSection> sections) : IQueryHandler<GetDesignSchemaQuery, DesignSchemas>
{
    public Task<Result<DesignSchemas>> HandleAsync(GetDesignSchemaQuery query, CancellationToken ct) =>
        Task.FromResult<Result<DesignSchemas>>(new DesignSchemas([.. sections.Where(s => DesignSections.All.Contains(s.Name) && (query.Section is null || s.Name == query.Section))
            .Select(s => new DesignSchema(s.Name, s.Description, s.Name == PagesSection.SectionName ? PagesSection.SchemaFor(query.Blocks) : s.ItemSchema))]));
}

internal sealed class EditDesignCommandHandler(IWishRepository wishes, IDraftEditor drafts, IUnitOfWork unitOfWork, DesignCheck check, ICurrentActor currentActor, TimeProvider clock)
    : ICommandHandler<EditDesignCommand, EditedDesign>
{
    public async Task<Result<EditedDesign>> HandleAsync(EditDesignCommand command, CancellationToken ct)
    {
        if (await wishes.FindAsync(command.WishId, ct) is not { } wish)
        {
            return WishErrors.NotFound;
        }

        var allowed = wish.Continue(currentActor.Get().Id, clock.GetUtcNow());
        if (!allowed.IsSuccess)
        {
            return allowed.Error;
        }

        var written = wish.Write((command.Edits ?? []).Sum(e => e.Value is { } value ? CountText(value) : 0));
        if (!written.IsSuccess)
        {
            return written.Error;
        }

        var edited = await drafts.EditAsync(wish.DraftId, command.Revision, command.Edits, DesignSections.All, ct);
        if (!edited.IsSuccess)
        {
            return edited.Error;
        }

        if (command.Edits is { Count: > 0 } edits)
        {
            wishes.Add(WishStep.Create(wish.Id, StepText.Of(edits), clock.GetUtcNow()));
        }

        // The check reads what is saved.
        await unitOfWork.SaveChangesAsync(ct);
        return new EditedDesign(edited.Value.Revision, await check.FindProblemsAsync(wish.DraftId, ct));
    }

    private static int CountText(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString()!.Length,
        JsonValueKind.Array => value.EnumerateArray().Sum(CountText),
        JsonValueKind.Object => value.EnumerateObject().Sum(p => p.Name.Length + CountText(p.Value)),
        _ => 0,
    };
}

internal sealed class FinishWishCommandHandler(IWishRepository wishes, ICurrentActor currentActor, TimeProvider clock) : ICommandHandler<FinishWishCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(FinishWishCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var answer = checks.Text(command.Answer, "answer", "The answer", DesignWish.LongestAnswer);
        if (checks.Error is { } error)
        {
            return error;
        }

        if (await wishes.FindAsync(command.WishId, ct) is not { } wish)
        {
            return WishErrors.NotFound;
        }

        var finished = wish.Finish(currentActor.Get().Id, answer, clock.GetUtcNow());
        return finished.IsSuccess ? wish.Id : finished.Error;
    }
}

internal sealed class DeclineWishCommandHandler(IWishRepository wishes, ICurrentActor currentActor, TimeProvider clock) : ICommandHandler<DeclineWishCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(DeclineWishCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var reason = checks.Text(command.Reason, "reason", "The reason", DesignWish.LongestAnswer);
        if (checks.Error is { } error)
        {
            return error;
        }

        if (await wishes.FindAsync(command.WishId, ct) is not { } wish)
        {
            return WishErrors.NotFound;
        }

        var declined = wish.Decline(currentActor.Get().Id, reason, clock.GetUtcNow());
        return declined.IsSuccess ? wish.Id : declined.Error;
    }
}

internal sealed class GetPicturesForDesignQueryHandler(IReadDb db) : IQueryHandler<GetPicturesForDesignQuery, PicturesForDesign>
{
    private const int PageSize = 100;

    public async Task<Result<PicturesForDesign>> HandleAsync(GetPicturesForDesignQuery query, CancellationToken ct)
    {
        var files = db.Query<MediaFile>().Where(m => !m.IsArchived);
        if (query.Before is { } before)
        {
            files = files.Where(m => m.Id.CompareTo(before) < 0);
        }

        return new PicturesForDesign(await files.OrderByDescending(m => m.Id).Take(PageSize)
            .Select(m => new PictureForDesign(m.Id, m.Description, m.Width, m.Height)).ToListAsync(ct));
    }
}

internal sealed class AddPictureForDesignCommandHandler(WebPictures pictures, IWishRepository wishes, IUnitOfWork unitOfWork, IReadDb db, ICurrentActor currentActor, TimeProvider clock) : ICommandHandler<AddPictureForDesignCommand, PictureForDesign>
{
    public async Task<Result<PictureForDesign>> HandleAsync(AddPictureForDesignCommand command, CancellationToken ct)
    {
        var worker = currentActor.Get().Id;
        if (!await db.Query<DesignWish>().AnyAsync(w => w.Id == command.WishId && w.Status == WishStatus.Working && w.WorkerId == worker, ct))
        {
            return WishErrors.NotYours;
        }

        var added = await pictures.AddAsync(command.Address, command.Base64, command.Description, ct);
        if (!added.IsSuccess)
        {
            return added.Error;
        }

        wishes.Add(WishStep.Create(command.WishId, $"Added a picture: {added.Value.Description}", clock.GetUtcNow()));
        await unitOfWork.SaveChangesAsync(ct);
        return new PictureForDesign(added.Value.Id, added.Value.Description, added.Value.Width, added.Value.Height);
    }
}
