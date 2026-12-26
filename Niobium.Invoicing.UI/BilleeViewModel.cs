using Niobium.Channel;
using Niobium.Invoicing.Browsing;
using System.ComponentModel.DataAnnotations;

namespace Niobium.Invoicing.UI;

[Display(Name = "Billee")]
public sealed class BilleeViewModel(BilleeApplicationCard card, PortalAccount account, long revision,
    PortalInvoiceSession session, INavigator navigator, Action<string> reportError) : BaseViewModel
{
    private bool busy;
    public override bool IsBusy => busy;
    public string Key => card.BilleeId.ToString("D");

    [Display(Name = "Name", Order = 0, GroupName = "0")]
    [DisplayMode(IsSubject = true)]
    public string Name => card.Name;
    [Display(Name = "Address", Order = 1, GroupName = "1")]
    public string? Address => card.AddressLine1;
    [Display(Name = "Business ID", Order = 2, GroupName = "1")]
    public string? BusinessID => card.BusinessID;
    [Display(Name = "Email", Order = 3, GroupName = "1")]
    public string? Email => card.Email;
    [Display(Name = "Currency", Order = 4, GroupName = "2")]
    public string Currency => card.Currency;

    [Display(Name = "Issue Invoice")]
    public async Task IssueAsync()
    {
        if (busy) return;
        busy = true;
        try
        {
            if (session.FindUnconfirmedDraftId(account, revision) is long pending)
            {
                // Resolve an ambiguous earlier submission rather than silently
                // replacing it with a new local invoice.
                await navigator.NavigateToAsync(FormattableString.Invariant($"/invoices/{pending}"));
                return;
            }
            Invoice invoice = await session.BuildAsync(account, revision, card.BilleeId);
            if (!session.IsEditableDraft(account, revision, invoice))
                throw new ApplicationException(InternalError.AuthenticationRequired);
            await navigator.NavigateToAsync(FormattableString.Invariant($"/invoices/{invoice.GetID()}"));
        }
        catch (Exception error) when (error is HttpRequestException or System.Text.Json.JsonException or
            InvalidOperationException or ApplicationException)
        {
            reportError("The Billee or your billing Profile could not be loaded. Reload the directory.");
        }
        finally { busy = false; }
    }
}
