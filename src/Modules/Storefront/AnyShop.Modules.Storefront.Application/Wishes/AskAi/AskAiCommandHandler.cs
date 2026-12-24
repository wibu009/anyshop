using AnyShop.Common.Application;
using AnyShop.Common.Application.Messaging;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Configuration.Contracts;
using AnyShop.Modules.Storefront.Application.Designer;
using AnyShop.Modules.Storefront.Application.Wishes.GetDraftActivity;
using AnyShop.Modules.Storefront.Domain.Designer;
using AnyShop.Modules.Storefront.Domain.Wishes;

namespace AnyShop.Modules.Storefront.Application.Wishes.AskAi;

internal sealed class AskAiCommandHandler(IWishRepository wishes, IDesignerRepository designers, DesignerAccounts accounts, IDraftEditor drafts, ICurrentActor currentActor, TimeProvider clock) : ICommandHandler<AskAiCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(AskAiCommand command, CancellationToken ct)
    {
        var checks = new InputChecks();
        var text = checks.Text(command.Text, "text", "Your wish", 2000);
        var page = checks.OptionalText(command.Page, "page", "The page", 100) ?? DesignWish.StartPage;
        checks.That(ConfigurationKey.IsValid(page[(page.IndexOf(':') + 1)..]) && page.Count(c => c == ':') <= 1, "page", "This is not a page.");
        checks.That(command.Id != Guid.Empty, "id", "The wish needs an ID.");
        if (checks.Error is { } error)
        {
            return error;
        }

        if (await wishes.FindAsync(command.Id, ct) is { } earlier)
        {
            // The browser asks again if an answer got lost. Something else is a mistake that must not get lost.
            return (earlier.DraftId, earlier.Text) == (command.DraftId, text) ? earlier.Id : WishErrors.IdTaken;
        }

        if (await drafts.FindAsync(command.DraftId, ct) is not { IsOpen: true })
        {
            return WishErrors.DraftClosed;
        }

        if (command.DesignerId is { } chosen)
        {
            if (await designers.FindAsync(chosen, ct) is not { } designer)
            {
                return DesignerErrors.NotFound;
            }

            if (await accounts.GetStateAsync(designer, ct) != DesignerState.Ready)
            {
                return WishErrors.Away;
            }
        }

        if (await wishes.IsAnyOpenAsync(command.DraftId, ct))
        {
            return WishErrors.OneAtATime;
        }

        wishes.Add(DesignWish.Create(command.Id, command.DraftId, text, page, command.DesignerId, currentActor.Get(), clock.GetUtcNow()));
        return command.Id;
    }
}

internal sealed class CancelWishCommandHandler(IWishRepository wishes, TimeProvider clock) : ICommandHandler<CancelWishCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(CancelWishCommand command, CancellationToken ct)
    {
        if (await wishes.FindAsync(command.Id, ct) is not { } wish)
        {
            return WishErrors.NotFound;
        }

        wish.Cancel(clock.GetUtcNow());
        return wish.Id;
    }
}
