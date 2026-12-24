using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Identity.Domain.Workers;

public static class AiWorkerErrors
{
    public static readonly Error NotFound = Error.NotFound("This AI worker does not exist.");
    public static readonly Error Closed = Error.Conflict("worker_closed", "This AI worker is closed for good. Create a new one.");

    public static readonly Error BuiltIn = Error.Conflict("worker_built_in", "This AI worker lives in the server and needs no key. Save its page \"AI employees\" again to start it anew.");

    public static Error Locked(string reason) => Error.Forbidden(
        $"This worker is locked, because it went over a limit: {reason}. The owner knows about it. Stop working.");
}
