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
        var claims = authenticator.AccessToken.Claims.ToArray();
        Claim[] subjects = claims.Where(c => c.Type == ClaimTypes.Sid).Take(2).ToArray();
        Claim[] groups = claims.Where(c => c.Type == ClaimTypes.GroupSid).Take(2).ToArray();
        if (subjects.Length != 1 || groups.Length != 1 || !Guid.TryParse(subjects[0].Value, out Guid biller) || biller == Guid.Empty
            || !Guid.TryParse(groups[0].Value, out Guid group) || group == Guid.Empty)
            throw new ApplicationException(InternalError.AuthenticationRequired);
        return new(biller, group);
    }
}

/// <summary>Only this browser's unsaved new invoice, never a persisted record or a table repository.</summary>
public sealed class PortalInvoiceSession(IAuthenticator authenticator, IInvoicingPlatformService platform,
    IProfileService<Biller> profiles)
{
    private PortalAccount? account;
    private Invoice? draft;

    public async Task<Invoice> BuildAsync(PortalAccount expected, Guid billeeId, CancellationToken cancellationToken = default)
    {
        PortalAccount current = await PortalAccount.ReadAsync(authenticator, cancellationToken);
        if (current != expected)
            throw new ApplicationException(InternalError.AuthenticationRequired);
        BilleeRecord selected = await platform.GetBilleeAsync(billeeId, cancellationToken);
        if (selected.BilleeId != billeeId || selected.DisabledAt.HasValue)
            throw new ApplicationException(InternalError.NotFound, "Billee is unavailable.");
        Biller profile = await profiles.RetrieveAsync(current.Group, current.Biller, cancellationToken: cancellationToken)
            ?? throw new ApplicationException(InternalError.NotFound, "Profile not found.");
        if (profile.GetUser() != current.Biller || profile.GetTenant() != current.Group
            || await PortalAccount.ReadAsync(authenticator, cancellationToken) != current)
            throw new ApplicationException(InternalError.Forbidden);
        BilleeDetails details = selected.Details;
        Billee billee = new()
        {
            Biller = current.Biller, ID = selected.BilleeId, Name = details.Name, Currency = details.Currency,
            Culture = details.Culture, TimeZone = details.TimeZone, BusinessID = details.BusinessID,
            Email = details.Email, Phone = details.Phone, InstantMessaging = details.InstantMessaging,
            AddressLine1 = details.AddressLine1, AddressLine2 = details.AddressLine2, City = details.City,
            Suburb = details.Suburb, State = details.State, Zipcode = details.Zipcode, Country = details.Country
        };
        account = current;
        draft = Invoice.BuildNew(Invoice.ParseID(DateTimeOffset.UtcNow), profile, billee);
        return draft;
    }

    public Invoice? TakeForEditor(PortalAccount current, long invoiceId)
    {
        if (account != current)
        {
            Clear();
            return null;
        }
        return draft?.GetID() == invoiceId ? draft : null;
    }

    public void Complete(PortalAccount current, long invoiceId)
    {
        if (account == current && draft?.GetID() == invoiceId)
            Clear();
    }

    private void Clear() { account = null; draft = null; }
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
