using Cod;

namespace Niobium.Invoicing
{
    public class InvoiceDomain(
        IRepository<Billee> billeeRepository,
        Lazy<IRepository<Invoice>> repository,
        Lazy<IRepository<InvoiceItem>> itemRepository,
        IEnumerable<IDomainEventHandler<IDomain<Invoice>>> eventHandlers,
        IInvoicingPlatformService platformService)
        : GenericDomain<Invoice>(repository, eventHandlers)
    {
        public async Task<List<InvoiceItem>> GetInvoiceItemsAsync(CancellationToken cancellationToken = default)
        {
            var invoice = await GetEntityAsync(cancellationToken);
            if (invoice == null || invoice.ETag == null)
            {
                return [];
            }

            return await itemRepository.Value.GetAsync(InvoiceItem.BuildPartitionKey(invoice.GetID()), cancellationToken: cancellationToken).ToListAsync(cancellationToken: cancellationToken);
        }

        public async Task<Billee> GetBilleeAsync(CancellationToken cancellationToken = default)
        {
            var invoice = await GetEntityAsync(cancellationToken) ?? throw new Cod.ApplicationException(InternalError.NotFound, "Invoice not found.");
            return await billeeRepository.RetrieveAsync(Billee.BuildPartitionKey(invoice.Biller), Billee.BuildRowKey(invoice.Billee), cancellationToken: cancellationToken) ?? throw new Cod.ApplicationException(InternalError.NotFound, "Billee not found.");
        }

        public async Task<InvoiceItem> BuildInvoiceItemAsync(CancellationToken cancellationToken = default)
        {
            var invoice = await GetEntityAsync(cancellationToken) ?? throw new Cod.ApplicationException(InternalError.NotFound, "Invoice not found.");
            var billee = await GetBilleeAsync(cancellationToken) ?? throw new Cod.ApplicationException(InternalError.NotFound, "Billee not found.");
            return InvoiceItem.BuildNew(invoice.GetID(), billee.Currency);
        }

        public async Task SaveAsync(IEnumerable<InvoiceItem> invoiceItems, CancellationToken cancellationToken = default)
        {
            await platformService.IssueInvoiceAsync(
                await GetEntityAsync(cancellationToken) ?? throw new Cod.ApplicationException(InternalError.NotFound, "Invoice not found."),
                invoiceItems,
                cancellationToken);
            await ReloadAsync(cancellationToken);
            var invoice = await GetEntityAsync(cancellationToken) ?? throw new Cod.ApplicationException(InternalError.NotFound, "Invoice not found.");
            await OnEvent(new InvoiceIssued(invoice.Biller, invoice.GetID()), cancellationToken);
        }
    }
}
