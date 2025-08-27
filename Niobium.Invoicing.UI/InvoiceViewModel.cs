using Niobium;
using Niobium.Channel;
using Niobium.Finance;
using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace Niobium.Invoicing.UI
{
    public class InvoiceViewModel(ILoadingStateService loadingStateService)
        : DomainViewModel<InvoiceDomain, Invoice>(loadingStateService)
    {
        [Display(Name = "Invoice Number")]
        public long? InvoiceNumber => Entity?.GetID() ?? null;

        [Display(Name = "Issue Date")]
        public string? Created
        {
            get
            {
                if (Entity == null)
                {
                    return null;
                }

                TimeZoneInfo tz = TimeZoneInfo.FindSystemTimeZoneById(Entity.TimeZone);
                return Entity.Created.ToDisplayLocalShortDate(tz);
            }
        }

        [Display(Name = "Tax")]
        public string TaxTotal
        {
            get
            {
                Amount amount = Entity == null ? default : new Amount(Entity.TaxCents, Entity.TaxCurrency);
                return amount.Currency.ToDisplayLocal(amount.Cents);
            }
        }

        [Display(Name = "Grand Total")]
        public string GrandTotal
        {
            get
            {
                Amount amount = Entity == null ? default : new Amount(Entity.GrandTotalCents, Entity.GrandTotalCurrency);
                return amount.Currency.ToDisplayLocal(amount.Cents);
            }
        }

        public CultureInfo? Culture => Entity == null ? null : Currency.GetCulture(Entity.Culture);
    }
}
