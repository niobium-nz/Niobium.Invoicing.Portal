using Cod;
using Cod.Profile;
using ApplicationException = Cod.ApplicationException;

namespace Niobium.Invoicing
{
    public class BilleeDomain(
        IProfileService<Biller> profileService,
        Lazy<IRepository<Billee>> repository,
        IEnumerable<IDomainEventHandler<IDomain<Billee>>> eventHandlers,
        Lazy<IDomainRepository<InvoiceDomain, Invoice>> invoiceRepo)
        : GenericDomain<Billee>(repository, eventHandlers)
    {
        public async Task IssueInvoiceAsync()
        {
            await IssueInvoiceAsync(CancellationToken.None);
        }

        public async Task IssueInvoiceAsync(CancellationToken cancellationToken)
        {
            Biller profile = await profileService.RetrieveAsync(cancellationToken: cancellationToken)
                ?? throw new ApplicationException(InternalError.NotFound, "Profile not found.");
            Billee billee = await GetEntityAsync(cancellationToken)
                ?? throw new ApplicationException(InternalError.NotFound, "Billee not found.");
            long invoiceID = DateTimeOffset.UtcNow.ToReverseUnixTimeMilliseconds();
            Invoice newInvoice = Invoice.BuildNew(invoiceID, profile, billee);
            InvoiceDomain invoiceDomain = await invoiceRepo.Value.BuildAsync(newInvoice, cancellationToken);
            await OnEvent(new InvoiceBuilt(newInvoice.Biller, newInvoice.GetID()), cancellationToken);
        }
    }
}
