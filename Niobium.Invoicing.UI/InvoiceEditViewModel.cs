using Cod;
using Cod.Channel;
using Cod.Finance;
using Cod.Identity;
using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace Niobium.Invoicing.UI
{
    public class InvoiceEditViewModel(
        IAuthenticator authenticator,
        ILoadingStateService loadingStateService,
        ICommand<LoadCommandParameter, LoadCommandResult<InvoiceDomain>> loadCommand)
            : DomainViewModel<InvoiceDomain, Invoice>(loadingStateService)
    {
        [Display(Name = "Payment Instructions")]
        [EditMode(IsRequired = true)]
        public string? PaymentInstructions
        {
            get => Entity?.PaymentInstructions;
            set { if (Entity != null) Entity.PaymentInstructions = value; }
        }

        [Display(Name = "Terms and conditions")]
        public string? Terms
        {
            get => Entity?.Terms;
            set { if (Entity != null) Entity.Terms = value; }
        }

        [Display(Name = "Invoice Cycle")]
        [EditMode(IsRequired = true, Control = PropertyControl.Dropdown)]
        public InvoiceCycle InvoiceCycle
        {
            get => (InvoiceCycle)(Entity?.InvoiceCycle ?? 0);
            set { if (Entity != null) Entity.InvoiceCycle = (int)value; }
        }

        [Display(Name = "Due Date")]
        [EditMode(IsRequired = true, Control = PropertyControl.Calendar, Calendar = CalendarKind.Day)]
        public DateTimeOffset? DueBy
        {
            get => Entity?.DueBy;
            set { if (value != null) Entity.DueBy = value.Value; }
        }

        [Display(Name = "Invoice Period")]
        [EditMode(IsRequired = true, Control = PropertyControl.Calendar)]
        public DateTimeOffset? InvoicePeriod
        {
            get => Entity?.BillingPeriodStartDay;
            set { if (value != null) Entity.BillingPeriodStartDay = value.Value; }
        }

        [Display(Name = "Sub Total")]
        [EditMode(Control = PropertyControl.Label)]
        public string SubTotal => Entity == null ? "0.00" : Entity.ToDisplaySubTotal(InvoiceItems.Select(i => i.Entity));

        [Display(Name = "Tax")]
        [EditMode(Control = PropertyControl.Label)]
        public string TaxTotal => Entity == null ? "0.00" : Entity.ToDisplayTaxTotal(InvoiceItems.Select(i => i.Entity));

        [Display(Name = "Grand Total")]
        [EditMode(Control = PropertyControl.Label)]
        public string GrandTotal => Entity == null ? "0.00" : Entity.ToDisplayGrandTotal(InvoiceItems.Select(i => i.Entity));

        [Display(Name = "Item")]
        public List<InvoiceItemViewModel> InvoiceItems { get; private set; } = [];

        [Display(Name = "Add Item")]
        public async Task NewInvoiceItemAsync()
        {
            if (Entity != null)
            {
                var invoiceItem = await Domain.BuildInvoiceItemAsync();
                var invoiceItemViewModel = new InvoiceItemViewModel(invoiceItem, Entity.Culture);
                InvoiceItems.Add(invoiceItemViewModel);
            }
        }

        [Display(Name = "Save Invoice")]
        public async Task SaveAsync()
        {
            if (Entity == null)
            {
                throw new Cod.ApplicationException(InternalError.BadRequest, "Invoice is not initialized.");
            }

            await Domain.SaveAsync(InvoiceItems.Select(i => i.Entity));
        }

        public CultureInfo Culture => Currency.GetCulture(Entity.Culture);

        public async Task InitializeAsync(long invoiceID, CancellationToken cancellationToken = default)
        {
            var user = await authenticator.GetUserIDAsync(cancellationToken);
            if (!user.HasValue)
            {
                return;
            }

            var loaded = await loadCommand.ExecuteAsync(new LoadCommandParameter(user.Value.ToString(), invoiceID.ToString()), cancellationToken);
            var domain = loaded.DomainsLoaded.Single();
            await InitializeAsync(domain, cancellationToken: cancellationToken);
        }

        protected async override Task OnInitializedAsync(CancellationToken cancellationToken)
        {
            var invoiceItems = await Domain.GetInvoiceItemsAsync(cancellationToken);
            InvoiceItems = [.. invoiceItems.Select(item => new InvoiceItemViewModel(item, Entity.Culture))];

            await base.OnInitializedAsync(cancellationToken);
        }
    }
}
