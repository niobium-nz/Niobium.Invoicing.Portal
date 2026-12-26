using Niobium.Identity;
using System.Security.Claims;
using Niobium.Profile;
using Niobium.Invoicing.Browsing;
using Niobium.Invoicing.Billees;

namespace Niobium.Invoicing;

/// <summary>The existing browser application bearer, independent of any storage token.</summary>
public sealed record PortalAccount(Guid Biller, Guid Group)
{
    public static async Task<PortalAccount> ReadAsync(IAuthenticator authenticator, CancellationToken cancellationToken = default)
    {
        if (!await authenticator.GetAuthenticateStatus(cancellationToken) || authenticator.AccessToken?.Claims == null)
            throw new ApplicationException(InternalError.AuthenticationRequired);
        return FromClaims(authenticator.AccessToken.Claims)
            ?? throw new ApplicationException(InternalError.AuthenticationRequired);
    }

    public static PortalAccount? FromPrincipal(ClaimsPrincipal principal)
        => principal.Identity?.IsAuthenticated == true ? FromClaims(principal.Claims) : null;

    private static PortalAccount? FromClaims(IEnumerable<Claim> source)
    {
        Claim[] claims = source.ToArray();
        Claim[] subjects = claims.Where(c => c.Type == ClaimTypes.Sid).Take(2).ToArray();
        Claim[] groups = claims.Where(c => c.Type == ClaimTypes.GroupSid).Take(2).ToArray();
        if (subjects.Length != 1 || groups.Length != 1 || !Guid.TryParse(subjects[0].Value, out Guid biller) || biller == Guid.Empty
            || !Guid.TryParse(groups[0].Value, out Guid group) || group == Guid.Empty)
            return null;
        return new(biller, group);
    }
}

/// <summary>One local, never-submitted draft including its editable lines.</summary>
public sealed record PortalLocalInvoiceDraft(Invoice Invoice, List<InvoiceItem> Items);

/// <summary>Only this browser's unsaved new invoice, never a persisted record or a table repository.</summary>
public sealed class PortalInvoiceSession(IAuthenticator authenticator, IInvoicingPlatformService platform,
    IProfileService<Biller> profiles)
{
    private PortalAccount? observedAccount;
    private bool observed;
    private PortalAccount? account;
    private PortalLocalInvoiceDraft? draft;
    private bool submissionUnconfirmed;
    private long buildTicket;

    public long AccountRevision { get; private set; }

    /// <summary>Called from the shared authentication-state notification, not request data.</summary>
    public bool ObserveAccount(PortalAccount? current)
    {
        if (observed && observedAccount == current)
            return false; // Ordinary renewal for the same owner keeps the local draft and lines.
        observed = true;
        observedAccount = current;
        AccountRevision++;
        Clear();
        return true;
    }

    public long Capture(PortalAccount current)
        => observed && observedAccount == current ? AccountRevision
            : throw new ApplicationException(InternalError.AuthenticationRequired);

    public bool IsCurrent(PortalAccount current, long revision)
        => observed && observedAccount == current && AccountRevision == revision;

    public long? FindUnconfirmedDraftId(PortalAccount current, long revision)
        => IsCurrent(current, revision) && account == current && submissionUnconfirmed ? draft?.Invoice.GetID() : null;

    public async Task<Invoice> BuildAsync(PortalAccount expected, long revision, Guid billeeId,
        Func<bool> isSelectionCurrent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(isSelectionCurrent);
        EnsureCurrentSelection();
        long ticket = ++buildTicket;
        PortalAccount current = await PortalAccount.ReadAsync(authenticator, cancellationToken);
        EnsureCurrentSelection();
        if (current != expected || !IsCurrent(current, revision))
            throw new ApplicationException(InternalError.AuthenticationRequired);
        if (ticket != buildTicket || FindUnconfirmedDraftId(current, revision).HasValue)
            throw new InvalidOperationException("Resolve the previous local invoice selection first.");

        BilleeRecord selected = await platform.GetBilleeAsync(billeeId, cancellationToken);
        EnsureCurrentSelection();
        if (selected.BilleeId != billeeId || selected.DisabledAt.HasValue)
            throw new ApplicationException(InternalError.NotFound, "Billee is unavailable.");
        Biller profile = await profiles.RetrieveAsync(current.Group, current.Biller, forceRefresh: true, cancellationToken: cancellationToken)
            ?? throw new ApplicationException(InternalError.NotFound, "Profile not found.");
        EnsureCurrentSelection();
        if (profile.GetUser() != current.Biller || profile.GetTenant() != current.Group
            || await PortalAccount.ReadAsync(authenticator, cancellationToken) != current || !IsCurrent(current, revision))
            throw new ApplicationException(InternalError.Forbidden);
        EnsureCurrentSelection();
        if (ticket != buildTicket || FindUnconfirmedDraftId(current, revision).HasValue)
            throw new InvalidOperationException("The previous local invoice selection is no longer current.");

        BilleeDetails details = selected.Details;
        Billee billee = new()
        {
            Biller = current.Biller, ID = selected.BilleeId, Name = details.Name, Currency = details.Currency,
            Culture = details.Culture, TimeZone = details.TimeZone, BusinessID = details.BusinessID,
            Email = details.Email, Phone = details.Phone, InstantMessaging = details.InstantMessaging,
            AddressLine1 = details.AddressLine1, AddressLine2 = details.AddressLine2, City = details.City,
            Suburb = details.Suburb, State = details.State, Zipcode = details.Zipcode, Country = details.Country
        };
        // No await after the last page/selection check: an obsolete card may
        // not replace a same-owner draft when its Billee or Profile read returns.
        Invoice invoice = Invoice.BuildNew(Invoice.ParseID(DateTimeOffset.UtcNow), profile, billee);
        EnsureCurrentSelection();
        account = current;
        draft = new(invoice, []);
        submissionUnconfirmed = false;
        return invoice;

        void EnsureCurrentSelection()
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!isSelectionCurrent())
                throw new OperationCanceledException("The Billee selection is no longer current.");
        }
    }

    public bool IsEditableDraft(PortalAccount current, long revision, Invoice invoice)
        => IsCurrent(current, revision) && account == current && !submissionUnconfirmed
            && ReferenceEquals(draft?.Invoice, invoice);

    public PortalLocalInvoiceDraft? TakeForEditor(PortalAccount current, long revision, long invoiceId)
    {
        if (!IsCurrent(current, revision))
            throw new ApplicationException(InternalError.AuthenticationRequired);
        return account == current && !submissionUnconfirmed && draft?.Invoice.GetID() == invoiceId ? draft : null;
    }

    public void AddDraftItem(PortalAccount current, long revision, Invoice invoice, InvoiceItem item)
    {
        if (!IsEditableDraft(current, revision, invoice) || draft == null)
            throw new InvalidOperationException("The local invoice is no longer editable.");
        draft.Items.Add(item);
    }

    /// <summary>Retire the local retry path before dispatching a possible server mutation.</summary>
    public void BeginDraftSubmission(PortalAccount current, long revision, Invoice invoice)
    {
        if (!IsEditableDraft(current, revision, invoice))
            throw new InvalidOperationException("The local invoice is no longer editable.");
        submissionUnconfirmed = true;
        buildTicket++; // A pending Billee selection must not overwrite this unsettled draft.
    }

    public void CompleteDraftSubmission(PortalAccount current, long revision, Invoice invoice)
    {
        if (IsCurrent(current, revision) && account == current && submissionUnconfirmed
            && ReferenceEquals(draft?.Invoice, invoice))
            Clear();
    }

    /// <summary>Call only after a fresh owned server read was fully verified for this invoice.</summary>
    public void CompleteReconciledDraft(PortalAccount current, long revision, long invoiceId)
    {
        if (FindUnconfirmedDraftId(current, revision) == invoiceId)
            Clear();
    }

    /// <summary>Explicitly discard only this local unresolved draft; no server action.</summary>
    public bool DiscardUnconfirmedDraft(PortalAccount current, long revision, long invoiceId)
    {
        if (FindUnconfirmedDraftId(current, revision) != invoiceId)
            return false;
        Clear();
        return true;
    }

    private void Clear()
    {
        account = null; draft = null; submissionUnconfirmed = false; buildTicket++;
    }
}

/// <summary>
/// Convert the owned presentation DTO only into the existing local invoice edit
/// request model. No synthetic storage keys, ETags or checkpoint state.
/// </summary>
public static class InvoiceEditorProjection
{
    public static Invoice Create(PortalAccount current, long invoiceId, InvoiceApplicationDetails value)
    {
        InvoiceBrowseDetails details = value.Details;
        InvoiceBrowseSummary summary = details.Summary;
        if (summary.InvoiceId != invoiceId || Invoice.ParseID(summary.IssuedAt) != invoiceId)
            throw new InvalidOperationException("Invoice identity did not match the requested record.");
        return new()
        {
            Biller = current.Biller, Tenant = current.Group, Created = summary.IssuedAt,
            BillerName = details.BillerName, BillerBusinessID = details.BillerBusinessId,
            Billee = summary.BilleeId, BilleeName = summary.BilleeName, BilleeBusinessID = details.BilleeBusinessId,
            BillerAddressLine1 = details.BillerAddress.AddressLine1, BillerAddressLine2 = details.BillerAddress.AddressLine2,
            BillerAddressSuburb = details.BillerAddress.Suburb, BillerAddressCity = details.BillerAddress.City,
            BillerAddressState = details.BillerAddress.State, BillerAddressCountry = details.BillerAddress.Country,
            BillerAddressZipcode = details.BillerAddress.PostalCode,
            BilleeAddressLine1 = details.BilleeAddress.AddressLine1, BilleeAddressLine2 = details.BilleeAddress.AddressLine2,
            BilleeAddressSuburb = details.BilleeAddress.Suburb, BilleeAddressCity = details.BilleeAddress.City,
            BilleeAddressState = details.BilleeAddress.State, BilleeAddressCountry = details.BilleeAddress.Country,
            BilleeAddressZipcode = details.BilleeAddress.PostalCode,
            Culture = value.Culture, TimeZone = value.TimeZone, SubtotalCurrency = value.SubtotalCurrency,
            TaxCurrency = value.TaxCurrency, GrandTotalCurrency = summary.Currency, SubtotalCents = summary.SubtotalCents,
            TaxCents = summary.TaxCents, GrandTotalCents = summary.GrandTotalCents, SettledCents = value.SettledCents,
            Particulars = value.Particulars, TaxKind = value.TaxKind, TaxRatePercentile = details.TaxRatePercentile,
            Reference = details.Reference, Terms = details.Terms, PaymentInstructions = details.PaymentInstructions,
            DueBy = details.DueBy, InvoiceCycle = details.BillingCycle, BillingPeriodStartDay = details.BillingPeriodStart,
            BillingPeriodEndDay = details.BillingPeriodEnd
        };
    }

    public static List<InvoiceItem> Items(Invoice invoice, InvoiceApplicationDetails value)
    {
        if (value.Details.LineStatus != InvoiceBrowseLineStatus.Verified || value.Details.Lines == null)
            throw new InvalidOperationException("The server could not verify the owned invoice lines.");
        var lines = value.Details.Lines;
        if (lines.Select(line => line.LineId).Distinct().Count() != lines.Count)
            throw new InvalidOperationException("Invoice line identities are not unique.");
        return [.. lines.Select(line => new InvoiceItem
        {
            Invoice = invoice.Created, ID = line.LineId, Subject = line.Subject, Description = line.Description,
            UnitPriceCurrency = line.UnitPriceCurrency, UnitPriceCents = line.UnitPriceCents, Quantity = line.Quantity,
            LineTotalCurrency = line.LineTotalCurrency, LineTotalCents = line.LineTotalCents
        })];
    }
}
