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
            Invoice? invoice = await GetEntityAsync(cancellationToken);
            if (invoice == null || invoice.ETag == null)
                return [];
            return invoice.GetItemLayout() switch
            {
                InvoiceItemLayout.Legacy => await itemRepository.Value.GetAsync(
                    InvoiceItem.BuildPartitionKey(invoice.GetID()), cancellationToken: cancellationToken).ToListAsync(cancellationToken: cancellationToken),
                InvoiceItemLayout.BillerScoped => await platformService.GetInvoiceItemsAsync(invoice, cancellationToken),
                _ => throw new InvalidOperationException("Unsupported invoice item layout.")
            };
        }

        public async Task<Billee> GetBilleeAsync(CancellationToken cancellationToken = default)
        {
            Invoice invoice = await GetEntityAsync(cancellationToken) ?? throw new ApplicationException(InternalError.NotFound, "Invoice not found.");
            return await billeeRepository.RetrieveAsync(Billee.BuildPartitionKey(invoice.Biller), Billee.BuildRowKey(invoice.Billee), cancellationToken: cancellationToken) ?? throw new ApplicationException(InternalError.NotFound, "Billee not found.");
        }

        public async Task<InvoiceItem> BuildInvoiceItemAsync(CancellationToken cancellationToken = default)
        {
            Invoice invoice = await GetEntityAsync(cancellationToken) ?? throw new ApplicationException(InternalError.NotFound, "Invoice not found.");
            Billee billee = await GetBilleeAsync(cancellationToken) ?? throw new ApplicationException(InternalError.NotFound, "Billee not found.");
            return InvoiceItem.BuildNew(invoice.GetID(), billee.Currency);
        }

        public async Task SaveAsync(IEnumerable<InvoiceItem> invoiceItems, CancellationToken cancellationToken = default)
        {
            await platformService.IssueInvoiceAsync(
                await GetEntityAsync(cancellationToken) ?? throw new ApplicationException(InternalError.NotFound, "Invoice not found."),
                invoiceItems,
                cancellationToken);
            await ReloadAsync(cancellationToken);
            Invoice invoice = await GetEntityAsync(cancellationToken) ?? throw new ApplicationException(InternalError.NotFound, "Invoice not found.");
            await OnEvent(new InvoiceIssued(invoice.Biller, invoice.GetID()), cancellationToken);
        }
    }
}
