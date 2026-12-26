using Niobium.Channel;
using Niobium.Identity;
using Niobium.Invoicing.Browsing;

namespace Niobium.Invoicing.UI;

public sealed class BilleeListViewModel(IAuthenticator authenticator, IInvoicingPlatformService service,
    PortalInvoiceSession session, INavigator navigator) : OwnedApplicationListViewModel<BilleeViewModel>(authenticator)
{
    protected override async Task<(IReadOnlyList<BilleeViewModel> Cards, string? Continuation)> GetPageAsync(
        PortalAccount current, string? cursor, CancellationToken cancellationToken)
    {
        BilleeApplicationPage page = await service.ListBilleesAsync(cursor, cancellationToken);
        return ([.. page.Billees.Select(card => new BilleeViewModel(card, current, session, navigator, ReportError))], page.NextCursor);
    }

    protected override string KeyOf(BilleeViewModel card) => card.Key;
}
