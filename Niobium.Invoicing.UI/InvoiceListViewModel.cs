using Niobium.Channel;
using Niobium.Identity;
using Niobium.Invoicing.Browsing;

namespace Niobium.Invoicing.UI;

public sealed class InvoiceListViewModel(IAuthenticator authenticator, IInvoicingPlatformService service,
    PortalInvoiceSession session, INavigator navigator) : OwnedApplicationListViewModel<InvoiceViewModel>(authenticator, session)
{
    protected override async Task<(IReadOnlyList<InvoiceViewModel> Cards, string? Continuation)> GetPageAsync(
        PortalAccount current, long revision, string? cursor, CancellationToken cancellationToken)
    {
        InvoiceApplicationPage page = await service.ListInvoicesAsync(cursor, cancellationToken);
        return ([.. page.Invoices.Select(card => new InvoiceViewModel(card, current, revision, Authenticator, Session, navigator, ReportError))], page.Continuation);
    }

    protected override string KeyOf(InvoiceViewModel card) => card.Key;
}
