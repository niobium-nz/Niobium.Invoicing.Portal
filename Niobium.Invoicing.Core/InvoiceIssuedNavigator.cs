using Cod;
using Cod.Channel;

namespace Niobium.Invoicing
{
    public class InvoiceIssuedNavigator(INavigator navigator) : DomainEventHandler<InvoiceDomain, InvoiceIssued>
    {
        public async override Task HandleCoreAsync(InvoiceIssued e, CancellationToken cancellationToken)
        {
            await navigator.NavigateToAsync($"/invoices", cancellationToken: cancellationToken);
        }
    }
}
