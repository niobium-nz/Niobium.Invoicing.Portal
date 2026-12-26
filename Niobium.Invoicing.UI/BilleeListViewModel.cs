using Niobium.Channel;
using Niobium.Identity;
using Niobium.Invoicing.Browsing;

namespace Niobium.Invoicing.UI;

public sealed class BilleeListViewModel(IAuthenticator authenticator, IInvoicingPlatformService service,
    PortalInvoiceSession session, INavigator navigator) : OwnedApplicationListViewModel<BilleeViewModel>(authenticator, session)
{
    // View models are transient; once this page is disposed its cards can no
    // longer select or replace the browser-local draft.
    private bool active = true;
    public void Deactivate() => active = false;

    private bool IsCurrent(BilleeViewModel card) => active && ContainsCurrentCard(card);

    protected override async Task<(IReadOnlyList<BilleeViewModel> Cards, string? Continuation)> GetPageAsync(
        PortalAccount current, long revision, string? cursor, CancellationToken cancellationToken)
    {
        BilleeApplicationPage page = await service.ListBilleesAsync(cursor, cancellationToken);
        return ([.. page.Billees.Select(card => new BilleeViewModel(card, current, revision, Session, navigator, IsCurrent, ReportError))], page.NextCursor);
    }

    protected override string KeyOf(BilleeViewModel card) => card.Key;
}
