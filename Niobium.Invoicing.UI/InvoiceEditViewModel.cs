using Niobium.Channel;
using Niobium.Finance;
using Niobium.Identity;
using Niobium.Invoicing.Browsing;
using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace Niobium.Invoicing.UI
{
    public class InvoiceEditViewModel(IAuthenticator authenticator, IInvoicingPlatformService service,
        PortalInvoiceSession session, INavigator navigator) : BaseViewModel
    {
        private PortalAccount? account;
        private long accountRevision;
        private bool busy;
        private bool editableState;
        public override bool IsBusy => busy;
        public Invoice? Entity { get; private set; }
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
        public string SubTotal => Entity == null ? "0.00" : CanEdit
            ? Entity.ToDisplaySubTotal(InvoiceItems.Select(i => i.Entity)) : Currency.Parse(Entity.SubtotalCurrency).ToDisplayLocal(Entity.SubtotalCents);

        [Display(Name = "Tax")]
        [EditMode(Control = PropertyControl.Label)]
        public string TaxTotal => Entity == null ? "0.00" : CanEdit
            ? Entity.ToDisplayTaxTotal(InvoiceItems.Select(i => i.Entity)) : Currency.Parse(Entity.TaxCurrency).ToDisplayLocal(Entity.TaxCents);

        [Display(Name = "Grand Total")]
        [EditMode(Control = PropertyControl.Label)]
        public string GrandTotal => Entity == null ? "0.00" : CanEdit
            ? Entity.ToDisplayGrandTotal(InvoiceItems.Select(i => i.Entity)) : Currency.Parse(Entity.GrandTotalCurrency).ToDisplayLocal(Entity.GrandTotalCents);

        [Display(Name = "Item")]
        public List<InvoiceItemViewModel> InvoiceItems { get; private set; } = [];

        // Verified application lines and the existing POST /invoices age
        // boundary. The server owns stored lifecycle, group and mutation rules.
        public bool ItemsLoaded { get; private set; }
        public bool CurrentAccount => account is not null && session.IsCurrent(account, accountRevision);
        public bool CanEdit => IsInitialized && CurrentAccount && ItemsLoaded && editableState && Entity != null &&
            DateTimeOffset.UtcNow - Entity.Created <= TimeSpan.FromMinutes(30);
        public bool WithinEditingWindow => Entity != null && DateTimeOffset.UtcNow - Entity.Created <= TimeSpan.FromMinutes(30);
        public string? ItemsError { get; private set; }

        [Display(Name = "Add Item")]
        public Task NewInvoiceItemAsync()
        {
            if (!busy && CanEdit && Entity != null)
            {
                InvoiceItem item = InvoiceItem.BuildNew(Entity.GetID(), Entity.GrandTotalCurrency);
                while (InvoiceItems.Any(line => line.Entity.ID == item.ID)) item.ID++;
                InvoiceItems.Add(new(item, Entity.Culture));
            }
            return Task.CompletedTask;
        }

        [Display(Name = "Save Invoice")]
        public async Task SaveAsync()
        {
            if (busy || !CanEdit || Entity == null || account == null)
                return;
            PortalAccount current = account;
            long revision = accountRevision;
            Invoice invoice = Entity;
            busy = true;
            OnRefreshRequested();
            try
            {
                if (await PortalAccount.ReadAsync(authenticator) != current || !session.IsCurrent(current, revision))
                    throw new ApplicationException(InternalError.AuthenticationRequired);
                await service.IssueInvoiceAsync(invoice, InvoiceItems.Select(i => i.Entity));
                // A successful in-flight server operation remains authoritative;
                // do not navigate or clear a different browser session afterward.
                session.Complete(current, revision, invoice.GetID());
                if (session.IsCurrent(current, revision))
                    await navigator.NavigateToAsync("/invoices");
            }
            catch (Exception error) when (error is HttpRequestException or System.Text.Json.JsonException or
                InvalidOperationException or ApplicationException)
            {
                ItemsLoaded = false;
                ItemsError = "Invoice save was not confirmed. Reload before editing or retrying.";
            }
            finally { busy = false; OnRefreshRequested(); }
        }

        public CultureInfo? Culture => Entity == null ? null : Currency.GetCulture(Entity.Culture);

        public async Task InitializeAsync(long invoiceID, CancellationToken cancellationToken = default)
        {
            if (busy) return;
            busy = true;
            ItemsLoaded = false;
            ItemsError = null;
            editableState = false;
            Entity = null;
            InvoiceItems = [];
            account = null;
            accountRevision = 0;
            OnRefreshRequested();
            try
            {
                PortalAccount current = await PortalAccount.ReadAsync(authenticator, cancellationToken);
                long revision = session.Capture(current);
                Invoice? draft = session.TakeForEditor(current, revision, invoiceID);
                if (draft != null)
                {
                    Entity = draft;
                    editableState = true;
                }
                else
                {
                    InvoiceApplicationDetails result = await service.GetInvoiceAsync(invoiceID, cancellationToken);
                    Entity = InvoiceEditorProjection.Create(current, invoiceID, result);
                    List<InvoiceItem> items = InvoiceEditorProjection.Items(Entity, result);
                    editableState = !result.Details.Summary.Cancelled && result.Details.Summary.Preparation is
                        InvoicePreparationStage.Draft or InvoicePreparationStage.Ready or InvoicePreparationStage.Retryable;
                    bool readOnly = !editableState || !WithinEditingWindow;
                    InvoiceItems = [.. items.Select(item => new InvoiceItemViewModel(item, Entity.Culture, readOnly))];
                }
                if (await PortalAccount.ReadAsync(authenticator, cancellationToken) != current || !session.IsCurrent(current, revision))
                    throw new ApplicationException(InternalError.AuthenticationRequired);
                account = current;
                accountRevision = revision;
                ItemsLoaded = true;
            }
            catch (Exception error) when (error is HttpRequestException or System.Text.Json.JsonException or
                InvalidCastException or InvalidOperationException or ApplicationException)
            {
                Entity = null;
                InvoiceItems = [];
                ItemsError = "Invoice lines could not be loaded or verified. Reload before editing.";
            }
            finally
            {
                busy = false;
                await base.InitializeAsync(cancellationToken: cancellationToken);
                OnRefreshRequested();
            }
        }
    }
}
