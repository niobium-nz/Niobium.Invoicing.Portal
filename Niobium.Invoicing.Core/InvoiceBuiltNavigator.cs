using Cod;
using Cod.Channel;

namespace Niobium.Invoicing
{
    public class InvoiceBuiltNavigator(INavigator navigator) : DomainEventHandler<BilleeDomain, InvoiceBuilt>
    {
        public async override Task HandleCoreAsync(InvoiceBuilt e, CancellationToken cancellationToken)
        {
            await navigator.NavigateToAsync($"/invoices/{e.Invoice}", cancellationToken: cancellationToken);
        }
    }
}
