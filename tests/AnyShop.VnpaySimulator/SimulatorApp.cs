using System.Net;
using System.Text.Json.Nodes;

namespace AnyShop.VnpaySimulator;

public static class SimulatorApp
{
    /// <param name="notifyAt">Where the shop listens for messages of the gateway. In reality it is set in the merchant portal.</param>
    public static WebApplication Build(string[] args, Uri? notifyAt, Simulator? simulator = null)
    {
        var builder = WebApplication.CreateSlimBuilder(args);
        builder.Services.AddSingleton(simulator ?? new Simulator());
        builder.Services.AddHttpClient();
        var app = builder.Build();

        app.MapGet("/paymentv2/vpcpay.html", (HttpContext context, Simulator all) =>
            all.Open(context.Request.QueryString.Value ?? "") is { } payment ? Page(Form(payment)) : Page("<h1>Wrong signature</h1>", 400));

        app.MapPost("/paymentv2/done/{reference}", async (string reference, HttpContext context, Simulator all, IHttpClientFactory clients) =>
        {
            if (all.Find(reference) is not { } payment)
            {
                return Page("<h1>Unknown payment</h1>", 404);
            }

            var form = await context.Request.ReadFormAsync();
            var answer = form["answer"].ToString();
            if (payment.Status == "01")
            {
                payment.Status = answer == "cancel" ? "24" : answer == "fail" ? "02" : "00";
                payment.Amount = answer == "less" ? payment.Asked / 200 * 100 : answer == "more" ? payment.Asked * 2 : payment.Asked;
            }

            // A lost message is normal, so the shop must also ask by itself.
            if (notifyAt is not null && form["silent"] != "on")
            {
                try
                {
                    await clients.CreateClient().GetAsync(new Uri($"{notifyAt}?{Simulator.Notify(payment)}"));
                }
                catch (HttpRequestException)
                {
                }
            }

            var back = payment.Request["vnp_ReturnUrl"];
            return Results.Redirect($"{back}{(back.Contains('?') ? '&' : '?')}{Simulator.Notify(payment)}");
        }).DisableAntiforgery();

        app.MapPost("/merchant_webapi/api/transaction", async (HttpContext context, Simulator all) =>
        {
            var request = await JsonNode.ParseAsync(context.Request.Body);
            if (all.Answer(request!.AsObject()) is { } answer)
            {
                return Results.Json(answer);
            }

            context.Abort();
            return Results.Empty;
        });
        return app;
    }

    private static string Form(SimulatedPayment payment) => $"""
        <h1>Practice VNPAY</h1>
        <p>This page plays the payment gateway. No real money moves.</p>
        <p><strong>{payment.Asked / 100:#,0} VND</strong>, {WebUtility.HtmlEncode(payment.Request["vnp_OrderInfo"])}</p>
        <form method="post" action="/paymentv2/done/{payment.Reference}">
          <p><button name="answer" value="pay">Pay</button> <button name="answer" value="cancel">Cancel</button></p>
          <p><button name="answer" value="fail">Let it fail</button> <button name="answer" value="less">Pay half</button>
             <button name="answer" value="more">Pay double</button></p>
          <p><label><input type="checkbox" name="silent"> Lose the message to the shop</label></p>
        </form>
        """;

    private static IResult Page(string body, int status = 200) => Results.Content($$"""
        <!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>Practice VNPAY</title>
        <style>body { font: 1rem/1.5 system-ui; max-width: 30rem; margin: 10vh auto; padding: 0 1rem } button { font: inherit; padding: .6rem 1rem; margin: 0 .5rem .5rem 0 }</style>
        {{body}}</html>
        """, "text/html", statusCode: status);
}
