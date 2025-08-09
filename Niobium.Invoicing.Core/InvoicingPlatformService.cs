using System.Text;
using System.Text.Json;
using JsonSerializer = System.Text.Json.JsonSerializer;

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
                ID = invoice.GetID(),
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
            var requestMessage = new HttpRequestMessage(method, uri)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(request, serializationOptions),
                    Encoding.UTF8,
                    "application/json")
            };

            var httpClient = httpClientFactory.CreateClient(Cod.Channel.Identity.Constants.PlatformAPIHttpClientName);
            var response = await httpClient.SendAsync(requestMessage, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                throw new Exception($"Request failed: {response.StatusCode} - {errorContent}");
            }
        }
    }
}
