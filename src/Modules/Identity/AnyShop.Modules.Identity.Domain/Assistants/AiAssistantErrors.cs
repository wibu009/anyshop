using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Identity.Domain.Assistants;

public static class AiAssistantErrors
{
    public static readonly Error PeopleOnly = Error.Forbidden("Only a person can manage AI assistants.");

    public static readonly Error NotFound = Error.NotFound("This AI assistant does not exist.");
}
