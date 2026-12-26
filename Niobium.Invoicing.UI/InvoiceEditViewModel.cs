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
        private bool localDraft;
        private bool missingUnconfirmedDraft;
        private bool active = true;
        private long? requestedInvoiceId;
        private long editorRevision;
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
        public bool CurrentAccount => active && account is not null && session.IsCurrent(account, accountRevision);
        public bool CanEdit => IsInitialized && CurrentAccount && ItemsLoaded && editableState && Entity != null &&
            Entity.GetID() == requestedInvoiceId && (!localDraft || account != null && session.IsEditableDraft(account, accountRevision, Entity)) &&
            WithinEditingWindow;
        public bool WithinEditingWindow => Entity != null && DateTimeOffset.UtcNow - Entity.Created <= TimeSpan.FromMinutes(30);
        public string? ItemsError { get; private set; }
        public bool CanReload => active && !busy && requestedInvoiceId.HasValue && ItemsError != null;
        public bool CanDiscardUnconfirmedDraft => !busy && missingUnconfirmedDraft && CurrentAccount &&
            account != null && requestedInvoiceId is long id && session.FindUnconfirmedDraftId(account, accountRevision) == id;

        private bool IsCurrentEditor(long revision, long id)
            => active && editorRevision == revision && requestedInvoiceId == id;

        [Display(Name = "Add Item")]
        public Task NewInvoiceItemAsync()
        {
            if (!busy && CanEdit && Entity != null && account != null)
            {
                InvoiceItem item = InvoiceItem.BuildNew(Entity.GetID(), Entity.GrandTotalCurrency);
                while (InvoiceItems.Any(line => line.Entity.ID == item.ID)) item.ID++;
                if (localDraft)
                    session.AddDraftItem(account, accountRevision, Entity, item);
                InvoiceItems.Add(new(item, Entity.Culture));
            }
            return Task.CompletedTask;
        }

        [Display(Name = "Save Invoice")]
        public async Task SaveAsync()
        {
            if (busy || !CanEdit || Entity == null || account == null || requestedInvoiceId is not long id)
                return;
            PortalAccount current = account;
            long revision = accountRevision;
            long editor = editorRevision;
            Invoice invoice = Entity;
            InvoiceItem[] items = [.. InvoiceItems.Select(i => i.Entity)];
            bool submittingLocalDraft = localDraft;
            busy = true;
            OnRefreshRequested();
            try
            {
                PortalAccount verified = await PortalAccount.ReadAsync(authenticator);
                // A route may have changed while the identity was being confirmed.
                // Do not dispatch a mutation from the obsolete editor.
                if (!IsCurrentEditor(editor, id))
                    return;
                if (verified != current || !session.IsCurrent(current, revision))
                    throw new ApplicationException(InternalError.AuthenticationRequired);
                if (submittingLocalDraft)
                    session.BeginDraftSubmission(current, revision, invoice);

                await service.IssueInvoiceAsync(invoice, items);

                // A successful in-flight server operation remains authoritative.
                // Complete only the exact local draft reference; do not navigate
                // or modify a different editor/account after its route changes.
                if (submittingLocalDraft)
                    session.CompleteDraftSubmission(current, revision, invoice);
                if (IsCurrentEditor(editor, id) && session.IsCurrent(current, revision))
                    await navigator.NavigateToAsync("/invoices");
            }
            catch (Exception error) when (error is HttpRequestException or System.Text.Json.JsonException or
                InvalidOperationException or ApplicationException or OperationCanceledException)
            {
                if (IsCurrentEditor(editor, id))
                {
                    ItemsLoaded = false;
                    ItemsError = "Invoice save was not confirmed. Check the server state before editing or retrying.";
                    missingUnconfirmedDraft = false;
                }
            }
            finally
            {
                if (IsCurrentEditor(editor, id))
                {
                    busy = false;
                    OnRefreshRequested();
                }
            }
        }

        public CultureInfo? Culture => Entity == null ? null : CultureInfo.GetCultureInfo(Entity.Culture);

        public Task InitializeAsync(long invoiceID, CancellationToken cancellationToken = default)
            => LoadAsync(invoiceID, force: false, cancellationToken);

        public Task ReloadAsync()
            => CanReload && requestedInvoiceId is long id ? LoadAsync(id, force: true) : Task.CompletedTask;

        private async Task LoadAsync(long invoiceID, bool force, CancellationToken cancellationToken = default)
        {
            // Parameter updates for the same route preserve unsaved input; a
            // different route immediately invalidates every previous callback.
            if (!active || !force && requestedInvoiceId == invoiceID)
                return;
            requestedInvoiceId = invoiceID;
            long editor = ++editorRevision;
            busy = true;
            IsInitialized = false;
            ItemsLoaded = false;
            ItemsError = null;
            missingUnconfirmedDraft = false;
            editableState = false;
            localDraft = false;
            Entity = null;
            InvoiceItems = [];
            account = null;
            accountRevision = 0;
            OnRefreshRequested();

            PortalAccount? loadingAccount = null;
            long revision = 0;
            bool reconciling = false;
            try
            {
                PortalAccount current = await PortalAccount.ReadAsync(authenticator, cancellationToken);
                if (!IsCurrentEditor(editor, invoiceID))
                    return;
                revision = session.Capture(current);
                loadingAccount = current;
                reconciling = session.FindUnconfirmedDraftId(current, revision) == invoiceID;
                PortalLocalInvoiceDraft? draft = session.TakeForEditor(current, revision, invoiceID);
                Invoice entity;
                List<InvoiceItem> items;
                bool editable;
                if (draft != null)
                {
                    entity = draft.Invoice;
                    items = draft.Items;
                    editable = true;
                }
                else
                {
                    // A submitted-but-unconfirmed local draft is deliberately
                    // never offered as an editable retry, even on a same-WASM
                    // remount. Verify the server's exact owned record first.
                    InvoiceApplicationDetails result = await service.GetInvoiceAsync(invoiceID, cancellationToken);
                    if (!IsCurrentEditor(editor, invoiceID))
                        return;
                    entity = InvoiceEditorProjection.Create(current, invoiceID, result);
                    items = InvoiceEditorProjection.Items(entity, result);
                    editable = !result.Details.Summary.Cancelled && result.Details.Summary.Preparation is
                        InvoicePreparationStage.Draft or InvoicePreparationStage.Ready or InvoicePreparationStage.Retryable;
                }
                PortalAccount confirmed = await PortalAccount.ReadAsync(authenticator, cancellationToken);
                if (!IsCurrentEditor(editor, invoiceID))
                    return;
                if (confirmed != current || !session.IsCurrent(current, revision))
                    throw new ApplicationException(InternalError.AuthenticationRequired);
                if (draft != null && !session.IsEditableDraft(current, revision, entity))
                    throw new InvalidOperationException("The local draft is no longer current.");
                if (reconciling)
                    session.CompleteReconciledDraft(current, revision, invoiceID);

                // The presentation model carries a locale (e.g. en-NZ), not a currency code.
                // Verify before exposing read-only date/item rendering.
                _ = CultureInfo.GetCultureInfo(entity.Culture);
                bool readOnly = !editable || DateTimeOffset.UtcNow - entity.Created > TimeSpan.FromMinutes(30);
                Entity = entity;
                InvoiceItems = [.. items.Select(item => new InvoiceItemViewModel(item, entity.Culture, readOnly))];
                editableState = editable;
                localDraft = draft != null;
                account = current;
                accountRevision = revision;
                ItemsLoaded = true;
            }
            catch (Exception error) when (error is HttpRequestException or System.Text.Json.JsonException or
                InvalidCastException or InvalidOperationException or ApplicationException or OperationCanceledException or ArgumentException)
            {
                if (!IsCurrentEditor(editor, invoiceID))
                    return;
                Entity = null;
                InvoiceItems = [];
                ItemsError = "Invoice lines could not be loaded or verified. Reload before editing.";
                // A fresh owned lookup found no record. Keep the uncertain
                // local draft fenced; only explicit local discard is available,
                // never automatic recreation or a repeat server mutation.
                if (reconciling && error is HttpRequestException { StatusCode: System.Net.HttpStatusCode.NotFound }
                    && loadingAccount != null && session.IsCurrent(loadingAccount, revision)
                    && session.FindUnconfirmedDraftId(loadingAccount, revision) == invoiceID)
                {
                    account = loadingAccount;
                    accountRevision = revision;
                    missingUnconfirmedDraft = true;
                    ItemsError = "The previous save was not confirmed and the invoice was not found. Check your invoices before starting again. You can discard this local draft; no server record will be changed.";
                }
            }
            finally
            {
                if (IsCurrentEditor(editor, invoiceID))
                {
                    busy = false;
                    await base.InitializeAsync(cancellationToken: cancellationToken);
                    OnRefreshRequested();
                }
            }
        }

        public async Task DiscardUnconfirmedDraftAsync()
        {
            if (!CanDiscardUnconfirmedDraft || account == null || requestedInvoiceId is not long id)
                return;
            PortalAccount current = account;
            long revision = accountRevision;
            long editor = editorRevision;
            busy = true;
            OnRefreshRequested();
            try
            {
                PortalAccount confirmed = await PortalAccount.ReadAsync(authenticator);
                if (!IsCurrentEditor(editor, id))
                    return;
                if (confirmed != current || !session.DiscardUnconfirmedDraft(current, revision, id))
                    throw new ApplicationException(InternalError.AuthenticationRequired);
                missingUnconfirmedDraft = false;
                await navigator.NavigateToAsync("/invoices");
            }
            catch (Exception error) when (error is HttpRequestException or System.Text.Json.JsonException or
                InvalidOperationException or ApplicationException or OperationCanceledException)
            {
                if (IsCurrentEditor(editor, id))
                    ItemsError = "The local draft could not be discarded. Reload the invoice.";
            }
            finally
            {
                if (IsCurrentEditor(editor, id))
                {
                    busy = false;
                    OnRefreshRequested();
                }
            }
        }

        /// <summary>Retire this page instance; late reads/saves cannot navigate or present state.</summary>
        public void Deactivate()
        {
            active = false;
            editorRevision++;
            ItemsLoaded = false;
            Entity = null;
            InvoiceItems = [];
        }
    }
}
