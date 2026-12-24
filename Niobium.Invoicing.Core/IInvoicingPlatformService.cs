namespace Niobium.Invoicing
{
    public interface IInvoicingPlatformService
    {
        Task<List<InvoiceItem>> GetInvoiceItemsAsync(Invoice invoice, CancellationToken cancellationToken = default);

        Task IssueInvoiceAsync(Invoice invoice, IEnumerable<InvoiceItem> invoiceItems, CancellationToken cancellationToken = default);
    }
}
