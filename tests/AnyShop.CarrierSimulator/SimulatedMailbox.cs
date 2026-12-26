using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using MimeKit;

namespace AnyShop.CarrierSimulator;

public sealed record SimulatedMail(string Recipient, string Subject, string Body);

/// <summary>A mail server that sends nothing on. It shows the messages of the shop on the page of the simulator.</summary>
public sealed class SimulatedMailbox(int port, ILogger<SimulatedMailbox> logger) : BackgroundService
{
    private const int Most = 1000;

    public ConcurrentQueue<SimulatedMail> Mails { get; } = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();
        while (!stoppingToken.IsCancellationRequested)
        {
            _ = AnswerAsync(await listener.AcceptTcpClientAsync(stoppingToken), stoppingToken);
        }
    }

    private async Task AnswerAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        {
            try
            {
                await TalkAsync(client.GetStream(), ct);
            }
            catch (Exception e) when (e is IOException or OperationCanceledException or FormatException)
            {
                logger.LogWarning(e, "The shop hung up.");
            }
        }
    }

    private async Task TalkAsync(Stream stream, CancellationToken ct)
    {
        // Every byte is one character, so nothing of a message changes on the way.
        using var reader = new StreamReader(stream, Encoding.Latin1);
        await using var writer = new StreamWriter(stream, Encoding.Latin1) { NewLine = "\r\n", AutoFlush = true };
        await writer.WriteLineAsync("220 practice mail server");
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            var word = line.Split(' ')[0].ToUpperInvariant();
            if (word == "DATA")
            {
                await writer.WriteLineAsync("354 go on");
                await ReadAsync(reader, ct);
            }

            await writer.WriteLineAsync(word == "QUIT" ? "221 bye" : "250 fine");
            if (word == "QUIT")
            {
                return;
            }
        }
    }

    private async Task ReadAsync(StreamReader reader, CancellationToken ct)
    {
        var text = new StringBuilder();
        while (await reader.ReadLineAsync(ct) is { } line && line != ".")
        {
            // A dot at the beginning is doubled on the way.
            text.Append(line.StartsWith('.') ? line[1..] : line).Append("\r\n");
        }

        using var message = await MimeMessage.LoadAsync(new MemoryStream(Encoding.Latin1.GetBytes(text.ToString())), ct);
        Mails.Enqueue(new SimulatedMail(message.To.Mailboxes.First().Address, message.Subject ?? "", message.TextBody ?? ""));
        while (Mails.Count > Most)
        {
            Mails.TryDequeue(out _);
        }
    }
}
