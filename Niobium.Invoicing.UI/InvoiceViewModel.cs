using Cod;
using Cod.Channel;
using Cod.Finance;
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

                var tz = TimeZoneInfo.FindSystemTimeZoneById(Entity.TimeZone);
                return Entity.Created.ToDisplayLocalShortDate(tz);
            }
        }

        [Display(Name = "Tax")]
        public string TaxTotal
        {
            get
            {
                var amount = new Amount(Entity.TaxCents, Entity.TaxCurrency);
                return amount.Currency.ToDisplayLocal(amount.Cents);
            }
        }

        [Display(Name = "Grand Total")]
        public string GrandTotal
        {
            get
            {
                var amount = new Amount(Entity.GrandTotalCents, Entity.GrandTotalCurrency);
                return amount.Currency.ToDisplayLocal(amount.Cents);
            }
        }
        public CultureInfo Culture => Currency.GetCulture(Entity.Culture);
    }
}
