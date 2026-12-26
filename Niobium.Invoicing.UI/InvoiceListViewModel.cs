using Niobium.Channel;
using Niobium.Identity;
using Niobium.Invoicing.Browsing;

namespace Niobium.Invoicing.UI;

public sealed class InvoiceListViewModel(IAuthenticator authenticator, IInvoicingPlatformService service,
    INavigator navigator) : OwnedApplicationListViewModel<InvoiceViewModel>(authenticator)
{
    protected override async Task<(IReadOnlyList<InvoiceViewModel> Cards, string? Continuation)> GetPageAsync(
        PortalAccount current, string? cursor, CancellationToken cancellationToken)
    {
        InvoiceApplicationPage page = await service.ListInvoicesAsync(cursor, cancellationToken);
        return ([.. page.Invoices.Select(card => new InvoiceViewModel(card, current, authenticator, navigator, ReportError))], page.Continuation);
    }

    protected override string KeyOf(InvoiceViewModel card) => card.Key;
}
