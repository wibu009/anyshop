using System.Text.Json.Nodes;

namespace AnyShop.Modules.Identity.Application.Abstractions;

/// <param name="Options">For the browser, in the form that WebAuthn defines.</param>
public sealed record PasskeyChallenge(Guid ChallengeId, JsonNode Options);
