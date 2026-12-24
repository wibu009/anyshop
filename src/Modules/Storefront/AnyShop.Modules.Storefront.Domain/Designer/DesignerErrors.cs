using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Storefront.Domain.Designer;

public static class DesignerErrors
{
    public static readonly Error NoSecrets = Error.Conflict("no_key", "The server has no key to encrypt secrets with. Set Secrets:Key, see docs/OPERATIONS.md.");
    public static readonly Error NotFound = Error.NotFound("This AI does not work here any more.");
    public static readonly Error Enough = Error.Conflict("enough_ai", $"A shop has at most {DesignerAccount.MostInShop} AIs. Remove one first.");
    public static readonly Error ChangedMeanwhile = Error.Conflict("ai_changed", "Somebody else changed or removed this AI in the meantime. Load the page again.");
    public static readonly Error NameTaken = Error.InvalidField("name", "Another AI has this name.");
    public static readonly Error BadKey = Error.InvalidField("key", "The provider refused this key.");
    public static readonly Error BadModel = Error.InvalidField("model", "The provider does not know this model, or this key may not use it.");
    public static readonly Error BadAddress = Error.InvalidField("address", "There is no AI at this address, or it does not know this model. Enter only the part before /chat/completions.");
    public static readonly Error NoMoney = Error.Conflict("ai_limit", "The provider refused: the account has no credit left, or it reached a limit there.");
    public static readonly Error CutOff = Error.Conflict("ai_cut_off", "The AI wanted to write more than fits into one answer. Try a smaller wish.");
    public static readonly Error TooExpensive = Error.Conflict("ai_too_expensive", "The wish needed more work of the AI than one wish may cost. Look at what it changed, or try a smaller wish.");
    public static readonly Error NoAnswer = Error.Conflict("ai_silent", "The provider does not answer as expected. Check the address and the model, or try again later.");
}
