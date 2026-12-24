using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Storefront.Domain.Wishes;

public static class WishErrors
{
    public static readonly Error NotFound = Error.NotFound("This wish does not exist.");
    public static readonly Error DraftClosed = Error.Conflict("draft_closed", "This draft is closed. Start a new one.");
    public static readonly Error IdTaken = Error.Conflict("wish_id_taken", "This wish was sent before with other words. Load the page again.");
    public static readonly Error OneAtATime = Error.Conflict("wish_open", "The AI still works on your last wish. Wait for it, or cancel it.");
    public static readonly Error Away = Error.Conflict("ai_away", "This AI cannot take a wish now. Ask another one, or whoever is free.");
    public static readonly Error TooMuchText = Error.Conflict("wish_too_long", $"One wish may write at most {DesignWish.MostText} characters. Finish now, and say what is missing.");
    public static readonly Error NotYours = Error.Conflict("wish_not_yours", "This wish is finished or cancelled, or another worker has it. Stop working on it and ask for the next one.");
}
