using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using EInvoice.Core.Resources;

namespace EInvoice.Core.Tests;

public class AssistantTests : StoreTestBase
{
    private const string Prompt = "Rechnung an Bäcker Schmitt, Beratung 500 Euro brutto";

    [Fact]
    public async Task Fills_in_the_draft()
    {
        var customer = TestData.Buyer();
        Store.Save(customer);
        var handler = new FakeHandler(HttpStatusCode.OK, Reply(new
        {
            reply = "Eingetragen.",
            customer = new { known_id = customer.Id },
            lines = new[] { new { name = "Beratung", quantity = 1, unit = Units.FlatRate, unit_price = 500, price_is_gross = true } },
            service_from = "2026-12-24",
            days = 30,
        }));
        var draft = Billing.New(DocumentKind.Invoice);

        var proposal = await Ask(handler, draft);
        ProposalApplier.Apply(proposal, draft, TestData.Company(), Store.Customers());

        Assert.Equal("Bonn", draft.Buyer.City);
        Assert.Equal(30, draft.Days);
        Assert.Equal(new DateOnly(2026, 12, 24), draft.ServiceFrom);
        Assert.Equal(500m, TaxRules.Calculate(draft, TestData.Company()).Gross);
        Assert.False(draft.IsLocked);
    }

    [Fact]
    public async Task Sends_neither_notes_nor_addresses_nor_bank_details()
    {
        var customer = TestData.Buyer();
        customer.Notes = "CONFIDENTIAL";
        Store.Save(customer);
        var handler = new FakeHandler(HttpStatusCode.OK, Reply(new { reply = "OK" }));

        await Ask(handler, Billing.New(DocumentKind.Invoice));

        Assert.DoesNotContain("CONFIDENTIAL", handler.SentBody);
        Assert.DoesNotContain(customer.Street, handler.SentBody);
        Assert.DoesNotContain("DE89", handler.SentBody);
        Assert.False(JsonNode.Parse(handler.SentBody)!["store"]!.GetValue<bool>());
    }

    public static TheoryData<HttpStatusCode, string, string> Errors => new()
    {
        { HttpStatusCode.TooManyRequests, "{}", Messages.AssistantQuotaExceeded },
        { HttpStatusCode.BadRequest, """[{"error":{"details":[{"reason":"API_KEY_INVALID"}]}}]""", Messages.AssistantKeyInvalid },
        { HttpStatusCode.OK, """{"steps":[]}""", Messages.AssistantIncomplete },
    };

    [Theory]
    [MemberData(nameof(Errors))]
    public async Task Explains_errors(HttpStatusCode status, string body, string expectedMessage)
    {
        var error = await Assert.ThrowsAsync<AssistantException>(() => Ask(new FakeHandler(status, body), new()));
        Assert.Equal(expectedMessage, error.Message);
    }

    private Task<Proposal> Ask(FakeHandler handler, BillingDocument draft) =>
        new GeminiAssistant(new HttpClient(handler), "key").AskAsync(Prompt, [], draft, TestData.Company(), Store.Customers(), Store.Articles(), Today);

    /// <summary>Wraps the answer the way the Interactions API does.</summary>
    private static string Reply(object answer) => JsonSerializer.Serialize(new
    {
        steps = new object[]
        {
            new { type = "thought", signature = "x" },
            new { type = "model_output", content = new[] { new { type = "text", text = JsonSerializer.Serialize(answer) } } },
        },
    });

    private sealed class FakeHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public string SentBody { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            SentBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }
}
