using Niobium.Channel;
using Niobium.Finance;
using Niobium.Identity;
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
            set
            {
                if (Entity != null)
                {
                    Entity.PaymentInstructions = value;
                }
            }
        }

        [Display(Name = "Terms and conditions")]
        public string? Terms
        {
            get => Entity?.Terms;
            set
            {
                if (Entity != null)
                {
                    Entity.Terms = value;
                }
            }
        }

        [Display(Name = "Invoice Cycle")]
        [EditMode(IsRequired = true, Control = PropertyControl.Dropdown)]
        public InvoiceCycle InvoiceCycle
        {
            get => (InvoiceCycle)(Entity?.InvoiceCycle ?? 0);
            set
            {
                if (Entity != null)
                {
                    Entity.InvoiceCycle = (int)value;
                }
            }
        }

        [Display(Name = "Due Date")]
        [EditMode(IsRequired = true, Control = PropertyControl.Calendar, Calendar = CalendarKind.Day)]
        public DateTimeOffset? DueBy
        {
            get => Entity?.DueBy;
            set
            {
                if (value != null && Entity != null)
                {
                    Entity.DueBy = value.Value;
                }
            }
        }

        [Display(Name = "Invoice Period")]
        [EditMode(IsRequired = true, Control = PropertyControl.Calendar)]
        public DateTimeOffset? InvoicePeriod
        {
            get => Entity?.BillingPeriodStartDay;
            set
            {
                if (value != null && Entity != null)
                {
                    Entity.BillingPeriodStartDay = value.Value;
                }
            }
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

        // Match the existing POST /invoices upper-age limit. The server remains authoritative.
        public bool ItemsLoaded { get; private set; }
        public bool CanEdit => ItemsLoaded && Entity != null &&
            DateTimeOffset.UtcNow - Entity.Created <= TimeSpan.FromMinutes(30);
        public string? ItemsError { get; private set; }

        [Display(Name = "Add Item")]
        public async Task NewInvoiceItemAsync()
        {
            if (IsInitialized && CanEdit)
            {
                InvoiceItem invoiceItem = await Domain.BuildInvoiceItemAsync();
                InvoiceItemViewModel invoiceItemViewModel = new(invoiceItem, Entity.Culture);
                InvoiceItems.Add(invoiceItemViewModel);
            }
        }

        [Display(Name = "Save Invoice")]
        public async Task SaveAsync()
        {
            if (IsInitialized && CanEdit)
            {
                await Domain.SaveAsync(InvoiceItems.Select(i => i.Entity));
            }
        }

        public CultureInfo? Culture => Entity == null ? null : Currency.GetCulture(Entity.Culture);

        public async Task InitializeAsync(long invoiceID, CancellationToken cancellationToken = default)
        {
            Guid? user = await authenticator.GetUserIDAsync(cancellationToken);
            if (!user.HasValue)
            {
                return;
            }

            LoadCommandResult<InvoiceDomain> loaded = await loadCommand.ExecuteAsync(new LoadCommandParameter(user.Value.ToString(), invoiceID.ToString()), cancellationToken);
            InvoiceDomain domain = loaded.DomainsLoaded.Single();
            await InitializeAsync(domain, cancellationToken: cancellationToken);
        }

        protected override async Task OnInitializedAsync(CancellationToken cancellationToken)
        {
            if (IsInitialized)
            {
                ItemsLoaded = false;
                ItemsError = null;
                InvoiceItems = [];
                try
                {
                    List<InvoiceItem> invoiceItems = await Domain.GetInvoiceItemsAsync(cancellationToken);
                    InvoiceItems = [.. invoiceItems.Select(item => new InvoiceItemViewModel(item, Entity.Culture))];
                    ItemsLoaded = true;
                }
                catch (HttpRequestException ex)
                {
                    ItemsError = $"Invoice lines could not be loaded (HTTP {(int?)ex.StatusCode ?? 0}). Reload before editing.";
                }
                catch (System.Text.Json.JsonException)
                {
                    ItemsError = "Invoice lines could not be read. Reload before editing.";
                }
                catch (Exception ex) when (ex is InvalidCastException or InvalidOperationException or ApplicationException)
                {
                    ItemsError = "Invoice lines could not be read. Reload before editing.";
                }
            }

            await base.OnInitializedAsync(cancellationToken);
        }
    }
}
