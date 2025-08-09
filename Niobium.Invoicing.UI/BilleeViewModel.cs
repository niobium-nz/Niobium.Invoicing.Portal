using Cod.Channel;
using System.ComponentModel.DataAnnotations;

namespace Niobium.Invoicing.UI
{
    [Display(Name = "Customer")]
    public class BilleeViewModel(ILoadingStateService loadingStateService)
        : DomainViewModel<BilleeDomain, Billee>(loadingStateService)
    {
        [Display(Name = "Name", Order = 0, GroupName = "0")]
        [DisplayMode(IsSubject = true)]
        public string Name => Entity.Name;

        [Display(Name = "Address", Order = 1, GroupName = "1")]
        public string Address => Entity.AddressLine1 ?? string.Empty;

        [Display(Name = "Business ID", Order = 2, GroupName = "1")]
        public string BusinessID => Entity.BusinessID ?? string.Empty;

        [Display(Name = "Email", Order = 3, GroupName = "1")]
        public string Email => Entity.Email ?? string.Empty;

        [Display(Name = "Currency", Order = 4, GroupName = "2")]
        public string Currency => Entity.Currency;

        [Display(Name = "Issue Invoice")]
        public Task IssueAsync() => Domain.IssueInvoiceAsync();
    }
}
