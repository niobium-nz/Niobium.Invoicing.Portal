using Niobium.Identity;
using Niobium.Profile;
using System.Security.Claims;

namespace Niobium.Invoicing
{
    public class BilleeDomain(
        IProfileService<Biller> profileService,
        Lazy<IRepository<Billee>> repository,
        IEnumerable<IDomainEventHandler<IDomain<Billee>>> eventHandlers,
        Lazy<IDomainRepository<InvoiceDomain, Invoice>> invoiceRepo,
        IAuthenticator authenticator)
        : GenericDomain<Billee>(repository, eventHandlers)
    {
        public async Task IssueInvoiceAsync()
        {
            await IssueInvoiceAsync(CancellationToken.None);
        }

        public async Task IssueInvoiceAsync(CancellationToken cancellationToken)
        {
            Guid user = await GetUserIDAsync(cancellationToken)
                ?? throw new ApplicationException(InternalError.AuthenticationRequired);
            Guid tenant = await GetTenantIDAsync(cancellationToken)
                ?? throw new ApplicationException(InternalError.AuthenticationRequired);
            Biller profile = await profileService.RetrieveAsync(tenant, user, cancellationToken: cancellationToken)
                ?? throw new ApplicationException(InternalError.NotFound, "Profile not found.");
            Billee billee = await GetEntityAsync(cancellationToken)
                ?? throw new ApplicationException(InternalError.NotFound, "Billee not found.");
            long invoiceID = DateTimeOffset.UtcNow.ToReverseUnixTimeMilliseconds();
            Invoice newInvoice = Invoice.BuildNew(invoiceID, profile, billee);
            await invoiceRepo.Value.BuildAsync(newInvoice, cancellationToken);
            await OnEvent(new InvoiceBuilt(newInvoice.Biller, newInvoice.GetID()), cancellationToken);
        }


        private async Task<Guid?> GetUserIDAsync(CancellationToken? cancellationToken = null)
        {
            cancellationToken ??= CancellationToken.None;
            bool authenticated = await authenticator.GetAuthenticateStatus(cancellationToken.Value);
            if (!authenticated)
            {
                return null;
            }

            string? id = await GetClaimAsync(ClaimTypes.Sid, cancellationToken.Value);
            return !string.IsNullOrWhiteSpace(id) && Guid.TryParse(id, out Guid result) ? result : null;
        }

        private async Task<Guid?> GetTenantIDAsync(CancellationToken? cancellationToken = null)
        {
            cancellationToken ??= CancellationToken.None;
            bool authenticated = await authenticator.GetAuthenticateStatus(cancellationToken.Value);
            if (!authenticated)
            {
                return null;
            }

            string? id = await GetClaimAsync(ClaimTypes.GroupSid, cancellationToken.Value);
            return !string.IsNullOrWhiteSpace(id) && Guid.TryParse(id, out Guid result) ? result : null;
        }

        private async Task<string?> GetClaimAsync(string claimType, CancellationToken? cancellationToken = null)
        {
            cancellationToken ??= CancellationToken.None;
            IEnumerable<Claim>? claims = await GetClaimsAsync(cancellationToken.Value);
            if (claims == null || !claims.Any())
            {
                return null;
            }

            Claim? claim = claims.SingleOrDefault(c => c.Type == claimType);
            return claim?.Value;
        }

        private async Task<IEnumerable<Claim>?> GetClaimsAsync(CancellationToken cancellationToken = default)
        {
            bool authenticated = await authenticator.GetAuthenticateStatus(cancellationToken);
            if (!authenticated)
            {
                return [];
            }

            List<Claim> result = [];

            if (authenticator.AccessToken != null && authenticator.AccessToken.Claims != null)
            {
                result.AddRange(authenticator.AccessToken.Claims);
            }

            if (authenticator.IDToken != null && authenticator.IDToken.Claims != null)
            {
                foreach (Claim? claim in authenticator.IDToken.Claims)
                {
                    if (claim != null && !result.Any(c => c.Type == claim.Type))
                    {
                        result.Add(claim);
                    }
                }
            }

            return result;
        }

    }
}
