using System.Net;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Storefront.Domain.Designer;
using Microsoft.Extensions.AI;

namespace AnyShop.Modules.Storefront.Infrastructure.Designer;

/// <summary>Watches what one wish costs. It tries again only if the provider surely did nothing, and never after a request that took too long.</summary>
/// <param name="pauses">How long to wait before each new try.</param>
internal sealed class CarefulChatClient(IChatClient inner, long mostTokens, TimeSpan[] pauses) : DelegatingChatClient(inner)
{
    private long _used;

    /// <summary>Hears what every answer used.</summary>
    public Action<long>? Used { get; init; }

    public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (_used > mostTokens)
        {
            throw new DesignerRefusedException(DesignerErrors.TooExpensive);
        }

        var sent = messages.ToList();
        for (var turn = 0; ; turn++)
        {
            try
            {
                var response = await base.GetResponseAsync(sent, options, cancellationToken);
                var used = response.Usage is { } usage ? usage.TotalTokenCount ?? (usage.InputTokenCount ?? 0) + (usage.OutputTokenCount ?? 0) : 0;
                _used += used;
                Used?.Invoke(used);
                // Half a step can look like a whole one.
                return response.FinishReason == ChatFinishReason.Length ? throw new DesignerRefusedException(DesignerErrors.CutOff) : response;
            }
            catch (Exception e) when (turn < pauses.Length && DesignerAi.StatusOf(e) is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable or (HttpStatusCode)529)
            {
                await Task.Delay(pauses[turn], cancellationToken);
            }
        }
    }
}

internal sealed class DesignerRefusedException(Error error) : Exception(error.Message)
{
    public Error Error => error;
}
