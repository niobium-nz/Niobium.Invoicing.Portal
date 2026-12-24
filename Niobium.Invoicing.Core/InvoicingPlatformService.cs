using Niobium.Finance;
using System.Text;

namespace Niobium.Invoicing
{
    internal class InvoicingPlatformService(IHttpClientFactory httpClientFactory)
        : IInvoicingPlatformService
    {
        public async Task<List<InvoiceItem>> GetInvoiceItemsAsync(Invoice invoice, CancellationToken cancellationToken = default)
        {
            using HttpRequestMessage request = new(HttpMethod.Get,
                FormattableString.Invariant($"/{invoice.Biller:D}/invoices/{invoice.GetID()}/items"));
            request.Headers.CacheControl = new() { NoStore = true };
            HttpClient client = httpClientFactory.CreateClient(Channel.Identity.Constants.PlatformAPIHttpClientName);
            using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            await using Stream content = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await content.UnmarshallAsync<List<InvoiceItem>>(cancellationToken: cancellationToken);
        }

        public async Task IssueInvoiceAsync(Invoice invoice, IEnumerable<InvoiceItem> invoiceItems, CancellationToken cancellationToken = default)
        {
            await SendRequest(HttpMethod.Post, "/invoices", new IssueInvoiceRequest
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
            }, cancellationToken);
        }

        private async Task SendRequest(HttpMethod method, string uri, object request, CancellationToken cancellationToken)
        {
            HttpRequestMessage requestMessage = new(method, uri)
            {
                Content = new StringContent(
                    JsonMarshaller.Marshall(request),
                    Encoding.UTF8,
                    "application/json")
            };

            HttpClient httpClient = httpClientFactory.CreateClient(Channel.Identity.Constants.PlatformAPIHttpClientName);
            HttpResponseMessage response = await httpClient.SendAsync(requestMessage, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                string errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new Exception($"Request failed: {response.StatusCode} - {errorContent}");
            }
        }
    }
}
