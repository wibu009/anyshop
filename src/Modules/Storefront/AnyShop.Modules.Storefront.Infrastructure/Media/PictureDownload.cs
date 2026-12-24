using System.Net;
using System.Net.Sockets;
using AnyShop.Common.Domain.Results;
using AnyShop.Modules.Storefront.Application.Media;
using AnyShop.Modules.Storefront.Domain.Media;

namespace AnyShop.Modules.Storefront.Infrastructure.Media;

/// <summary>
/// Loads pictures from public servers only. The address is checked at the moment of the connection, also after a redirect,
/// because a public name can lead to an internal address.
/// </summary>
internal sealed class PictureDownload(HttpClient http) : IPictureDownload
{
    private const int MostBytes = 1_000_000;

    /// <summary>A proxy would connect in our place and skip the check, so none is used.</summary>
    public static SocketsHttpHandler CreateHandler() => new()
    {
        UseProxy = false, UseCookies = false, MaxAutomaticRedirections = 3, ConnectTimeout = TimeSpan.FromSeconds(5), ConnectCallback = ConnectAsync,
    };

    public async Task<Result<byte[]>> GetAsync(Uri address, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode)
            {
                return MediaErrors.NotReached;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            var buffer = new byte[MostBytes + 1];
            var length = 0;
            // HttpClient.Timeout ends with the headers, so a slow server gets a time of its own for the rest.
            using var patience = CancellationTokenSource.CreateLinkedTokenSource(ct);
            patience.CancelAfter(http.Timeout);
            for (int read; length < buffer.Length && (read = await stream.ReadAsync(buffer.AsMemory(length), patience.Token)) > 0;)
            {
                length += read;
            }

            return length > MostBytes ? MediaErrors.TooLarge : buffer[..length];
        }
        catch (Exception e) when (!ct.IsCancellationRequested && e is HttpRequestException or IOException or OperationCanceledException)
        {
            return MediaErrors.NotReached;
        }
    }

    private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken ct)
    {
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);
        if (context.DnsEndPoint.Port != 443 || addresses.Length == 0 || !addresses.All(IsPublic))
        {
            throw new HttpRequestException("This address is not public.");
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            // The addresses that were checked, not the name: it could lead somewhere else a moment later.
            await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, ct);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    internal static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            // Only 2000::/3 is public. Out of that, 6to4, Teredo and documentation addresses can hide or mean something else.
            var six = address.GetAddressBytes();
            return (six[0] & 0xE0) == 0x20 && !(six[0] == 0x20 && six[1] == 0x02) && !(six[0] == 0x20 && six[1] == 0x01 && six[2] < 0x02)
                && !(six[0] == 0x20 && six[1] == 0x01 && six[2] == 0x0D && six[3] == 0xB8);
        }

        var b = address.GetAddressBytes();
        return b[0] switch
        {
            0 or 10 or 127 or >= 224 => false,
            100 => b[1] is < 64 or > 127,
            169 => b[1] != 254,
            172 => b[1] is < 16 or > 31,
            192 => b[1] != 168 && !(b[1] == 0 && b[2] is 0 or 2) && !(b[1] == 88 && b[2] == 99),
            198 => b[1] is not (18 or 19) && !(b[1] == 51 && b[2] == 100),
            203 => !(b[1] == 0 && b[2] == 113),
            _ => true,
        };
    }
}
