using Niobium;
using Niobium.Channel;

namespace Niobium.Invoicing
{
    public class InvoiceIssuedNavigator(INavigator navigator) : DomainEventHandler<InvoiceDomain, InvoiceIssued>
    {
        public override async Task HandleCoreAsync(InvoiceIssued e, CancellationToken cancellationToken)
        {
            await navigator.NavigateToAsync($"/invoices", cancellationToken: cancellationToken);
        }
    }
}
