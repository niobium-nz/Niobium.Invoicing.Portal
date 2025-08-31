using System.Text;
using System.Text.Json;

namespace Niobium.Invoicing
{
    internal class InvoicingPlatformService(IHttpClientFactory httpClientFactory)
        : IInvoicingPlatformService
    {
        private static readonly JsonSerializerOptions serializationOptions = new(JsonSerializerDefaults.Web);

        public async Task IssueInvoiceAsync(Invoice invoice, IEnumerable<InvoiceItem> invoiceItems, CancellationToken cancellationToken = default)
        {
            await SendRequest(HttpMethod.Post, "/invoices", new IssueInvoiceRequest
            {
                InvoiceID = invoice.GetID(),
                BilleeID = invoice.Billee,
                BillerID = invoice.Biller,
                InvoiceItems = [.. invoiceItems],
                Particulars = invoice.Particulars,
                Reference = invoice.Reference,
                InvoiceCycle = invoice.InvoiceCycle,
                BillingPeriodStartDay = invoice.BillingPeriodStartDay,
                BillingPeriodEndDay = invoice.BillingPeriodEndDay,
                DueBy = invoice.DueBy,
                Terms = invoice.Terms,
                PaymentInstructions = invoice.PaymentInstructions,
                NotifyBillee = false,
            }, cancellationToken);
        }

        private async Task SendRequest(HttpMethod method, string uri, object request, CancellationToken cancellationToken)
        {
            HttpRequestMessage requestMessage = new(method, uri)
            {
                Content = new StringContent(
                    System.Text.Json.JsonSerializer.Serialize(request, serializationOptions),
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
