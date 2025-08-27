using Niobium;
using Niobium.Channel;

namespace Niobium.Invoicing
{
    public class InvoiceBuiltNavigator(INavigator navigator) : DomainEventHandler<BilleeDomain, InvoiceBuilt>
    {
        public override async Task HandleCoreAsync(InvoiceBuilt e, CancellationToken cancellationToken)
        {
            await navigator.NavigateToAsync($"/invoices/{e.Invoice}", cancellationToken: cancellationToken);
        }
    }
}
