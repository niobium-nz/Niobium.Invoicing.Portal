using Niobium.Finance;
using Niobium.Invoicing.Billees;
using Niobium.Invoicing.Browsing;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text;

namespace Niobium.Invoicing;

internal sealed class InvoicingPlatformService(IHttpClientFactory httpClientFactory)
    : IInvoicingPlatformService
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    public Task<BilleeApplicationPage> ListBilleesAsync(string? cursor, CancellationToken cancellationToken = default)
        => QueryAsync<BilleeDirectoryQuery, BilleeApplicationPage>("/billees/query", new(Cursor: cursor), cancellationToken);

    public Task<BilleeRecord> GetBilleeAsync(Guid billeeId, CancellationToken cancellationToken = default)
        => QueryAsync<BilleeLookupQuery, BilleeRecord>("/billees/get", new(billeeId), cancellationToken);

    public Task<InvoiceApplicationPage> ListInvoicesAsync(string? cursor, CancellationToken cancellationToken = default)
        => QueryAsync<InvoiceDirectoryQuery, InvoiceApplicationPage>("/invoices/query", new(Continuation: cursor), cancellationToken);

    public Task<InvoiceApplicationDetails> GetInvoiceAsync(long invoiceId, CancellationToken cancellationToken = default)
        => QueryAsync<InvoiceLookupQuery, InvoiceApplicationDetails>("/invoices/get", new(invoiceId), cancellationToken);

    private HttpClient Client() => httpClientFactory.CreateClient(Channel.Identity.Constants.PlatformAPIHttpClientName);

    private static HttpRequestMessage Request<T>(string path, T input)
    {
        HttpRequestMessage request = new(HttpMethod.Post, path) { Content = JsonContent.Create(input, options: WebJson) };
        request.Headers.CacheControl = new() { NoStore = true };
        return request;
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        try
        {
            return await client.SendAsync(request, cancellationToken);
        }
        catch (Polly.ExecutionRejectedException error)
        {
            // A timeout/open circuit does not establish the outcome of a server
            // mutation. Surface a status-less transport failure to the existing
            // UI boundary; it must never be mistaken for an owned 404.
            throw new HttpRequestException("The authenticated application request did not complete.", error);
        }
    }

    private async Task<TResult> QueryAsync<TQuery, TResult>(string endpoint, TQuery input, CancellationToken cancellationToken)
        where TResult : class
    {
        using HttpClient client = Client();
        using HttpRequestMessage request = Request(endpoint, input);
        using HttpResponseMessage response = await SendAsync(client, request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<TResult>(WebJson, cancellationToken)
            ?? throw new JsonException("Missing application query response.");
    }

    public async Task IssueInvoiceAsync(Invoice invoice, IEnumerable<InvoiceItem> invoiceItems, CancellationToken cancellationToken = default)
    {
        using HttpClient client = Client();
        var payload = new IssueInvoiceRequest
        {
            InvoiceID = invoice.GetID(),
            BilleeID = invoice.Billee,
            BillerID = invoice.Biller,
            InvoiceItems = [.. invoiceItems.Where(i => i.Quantity > 0 && i.UnitPriceCents > 0)],
            Particulars = invoice.Particulars,
            Reference = invoice.Reference,
            InvoiceCycle = invoice.InvoiceCycle,
            BillingPeriodStartDay = invoice.BillingPeriodStartDay,
            BillingPeriodEndDay = invoice.BillingPeriodEndDay,
            DueBy = invoice.DueBy,
            Terms = invoice.Terms,
            PaymentInstructions = invoice.PaymentInstructions,
            NotifyBillee = false,
            Settled = new Amount(invoice.SettledCents, invoice.GrandTotalCurrency),
            Tenant = invoice.Tenant,
        };
        using HttpRequestMessage request = new(HttpMethod.Post, "/invoices")
        {
            Content = new StringContent(JsonMarshaller.Marshall(payload), Encoding.UTF8, "application/json")
        };
        request.Headers.CacheControl = new() { NoStore = true };
        using HttpResponseMessage response = await SendAsync(client, request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
