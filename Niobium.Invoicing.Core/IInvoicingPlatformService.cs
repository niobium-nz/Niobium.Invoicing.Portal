namespace Niobium.Invoicing
{
    public interface IInvoicingPlatformService
    {
        Task IssueInvoiceAsync(Invoice invoice, IEnumerable<InvoiceItem> invoiceItems, CancellationToken cancellationToken = default);
    }
}
