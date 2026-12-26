using Niobium.Channel;
using Niobium.Finance;
using Niobium.Identity;
using Niobium.Invoicing.Browsing;
using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace Niobium.Invoicing.UI;

public sealed class InvoiceViewModel(InvoiceApplicationCard card, PortalAccount account, long revision,
    IAuthenticator authenticator, PortalInvoiceSession session, INavigator navigator, Action<string> reportError) : BaseViewModel
{
    public override bool IsBusy => false;
    public string Key => card.Summary.InvoiceId.ToString(CultureInfo.InvariantCulture);

    [Display(Name = "Invoice Number")]
    public long InvoiceNumber => card.Summary.InvoiceId;
    [Display(Name = "Issue Date")]
    public string Created => card.Summary.IssuedAt.ToDisplayLocalShortDate(TimeZoneInfo.FindSystemTimeZoneById(card.TimeZone));
    [Display(Name = "Tax")]
    public string TaxTotal => Currency.Parse(card.TaxCurrency).ToDisplayLocal(card.Summary.TaxCents);
    [Display(Name = "Grand Total")]
    public string GrandTotal => Currency.Parse(card.Summary.Currency).ToDisplayLocal(card.Summary.GrandTotalCents);
    public CultureInfo Culture => CultureInfo.GetCultureInfo(card.Culture);

    [Display(Name = "View Invoice")]
    public async Task ViewAsync()
    {
        try
        {
            if (await PortalAccount.ReadAsync(authenticator) != account || !session.IsCurrent(account, revision))
                throw new ApplicationException(InternalError.AuthenticationRequired);
            await navigator.NavigateToAsync("/invoices/" + Key);
        }
        catch (ApplicationException)
        {
            reportError("The current account changed. Reload the invoice list.");
        }
    }
}
