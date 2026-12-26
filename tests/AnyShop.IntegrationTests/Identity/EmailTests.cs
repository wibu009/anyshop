using System.Net;
using System.Net.Sockets;
using System.Text;
using AnyShop.IntegrationTests.Abstractions;

namespace AnyShop.IntegrationTests.Identity;

public sealed class EmailTests
{
    /// <summary>The background worker sends a real email through SMTP, and the link in it works.</summary>
    [Fact]
    public async Task A_warning_reaches_the_owner_by_email_with_a_link_that_works()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        await using var database = await TestDatabase.CreateAsync();
        await using var factory = new ShopFactory(database.ConnectionString)
        {
            UsesRealMail = true,
            Settings = new()
            {
                ["Mail:Host"] = "127.0.0.1", ["Mail:Port"] = ((IPEndPoint)server.LocalEndpoint).Port.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["Mail:From"] = "shop@example.test", ["Mail:UseTls"] = "false",
            },
        };
        var owner = await factory.SignInAsync();
        Assert.Contains("new device", await ReceiveAsync(server));
        await owner.ConfirmAsync();
        await owner.AddPasskeyAsync(new SoftwareAuthenticator());
        Assert.Contains("A security setting changed", await ReceiveAsync(server));

        await owner.SetRefundLimitAsync(5);
        Assert.Contains("5 VND", await ReceiveAsync(server));
        await database.ExecuteAsync(
            """
            INSERT INTO orders (id, number, channel, location_id, status, payment_status, fulfillment_status, currency, total, owed, prices_include_tax, fingerprint, created_at, actor_type, actor_id, account_tracking_hashes)
            SELECT gen_random_uuid(), 'C-1', 'Counter', id, 'Completed', 'Paid', 'Fulfilled', 'VND', 0, 0, true, 'x', now(), 'Human', gen_random_uuid(), '{}' FROM locations LIMIT 1
            """);
        await owner.SetRefundLimitAsync(500);
        var mail = await ReceiveAsync(server);

        Assert.Contains("To: test.owner@example.test", mail);
        var token = new Mail("", "", mail).CancelToken;
        Assert.Equal(HttpStatusCode.NoContent, (await factory.CreateBrowser().SendAsync(HttpMethod.Post, "/api/security/cancel-by-link", new { token })).Status);
    }

    /// <summary>Just enough of a mail server to accept one message. Returns its text, without the line breaks of the encoding.</summary>
    private static async Task<string> ReceiveAsync(TcpListener server)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        using var client = await server.AcceptTcpClientAsync(timeout.Token);
        using var reader = new StreamReader(client.GetStream(), Encoding.ASCII);
        await using var writer = new StreamWriter(client.GetStream(), Encoding.ASCII) { AutoFlush = true, NewLine = "\r\n" };
        await writer.WriteLineAsync("220 test");
        var message = new StringBuilder();
        while (await reader.ReadLineAsync(timeout.Token) is { } line)
        {
            if (line == "DATA")
            {
                await writer.WriteLineAsync("354 go on");
                while (await reader.ReadLineAsync(timeout.Token) is { } text && text != ".")
                {
                    message.AppendLine(text);
                }
            }

            await writer.WriteLineAsync(line == "QUIT" ? "221 bye" : "250 ok");
            if (line == "QUIT")
            {
                break;
            }
        }

        return message.ToString().Replace("=\r\n", "").Replace("=\n", "").Replace("=3D", "=");
    }
}
