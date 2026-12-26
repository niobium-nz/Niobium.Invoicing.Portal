using Niobium.Invoicing.Billees;
using Niobium.Invoicing.Browsing;

namespace Niobium.Invoicing;

public interface IInvoicingPlatformService
{
    Task<BilleeApplicationPage> ListBilleesAsync(string? cursor, CancellationToken cancellationToken = default);
    Task<BilleeRecord> GetBilleeAsync(Guid billeeId, CancellationToken cancellationToken = default);
    Task<InvoiceApplicationPage> ListInvoicesAsync(string? cursor, CancellationToken cancellationToken = default);
    Task<InvoiceApplicationDetails> GetInvoiceAsync(long invoiceId, CancellationToken cancellationToken = default);
    Task IssueInvoiceAsync(Invoice invoice, IEnumerable<InvoiceItem> invoiceItems, CancellationToken cancellationToken = default);
}
