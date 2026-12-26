using System.Collections;
using Niobium.Channel;
using Niobium.Identity;

namespace Niobium.Invoicing.UI;

/// <summary>UI pagination over owned application DTOs, never a generic Table query.</summary>
public abstract class OwnedApplicationListViewModel<TCard>(IAuthenticator authenticator, PortalInvoiceSession session) : BaseViewModel, IListViewModel
    where TCard : class, IViewModel
{
    protected IAuthenticator Authenticator { get; } = authenticator;
    protected PortalInvoiceSession Session { get; } = session;
    private readonly List<TCard> cards = [];
    private readonly HashSet<string> keys = new(StringComparer.Ordinal);
    private PortalAccount? account;
    private long accountRevision;
    private string? continuation;
    private bool busy;
    public override bool IsBusy => busy;
    private bool CurrentAccount => account is not null && Session.IsCurrent(account, accountRevision);
    public bool HasMore => CurrentAccount && !String.IsNullOrEmpty(continuation);
    public int Revision { get; private set; }

    protected abstract Task<(IReadOnlyList<TCard> Cards, string? Continuation)> GetPageAsync(PortalAccount current,
        long revision, string? cursor, CancellationToken cancellationToken);
    protected abstract string KeyOf(TCard card);

    // A refresh or owner transition removes the old card itself, not just its
    // displayed row. Pagination leaves already-loaded cards current.
    protected bool ContainsCurrentCard(TCard card) => CurrentAccount && cards.Contains(card);

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (!IsInitialized)
            await RefreshAsync(cancellationToken);
    }

    public override Task RefreshAsync(CancellationToken cancellationToken = default) => LoadAsync(reset: true, cancellationToken);
    public Task LoadMoreAsync(CancellationToken cancellationToken = default) => LoadAsync(reset: false, cancellationToken);

    protected void ReportError(string message)
    {
        SetError(message);
        OnRefreshRequested();
    }

    private async Task LoadAsync(bool reset, CancellationToken cancellationToken)
    {
        if (busy || !reset && !HasMore)
            return;
        busy = true;
        ErrorMessage = null;
        if (reset) Clear();
        OnRefreshRequested();
        try
        {
            PortalAccount current = await PortalAccount.ReadAsync(Authenticator, cancellationToken);
            long revision = Session.Capture(current);
            if (!reset && (current != account || revision != accountRevision))
            {
                Clear();
                throw new ApplicationException(InternalError.AuthenticationRequired);
            }
            string? cursor = continuation;
            var result = await GetPageAsync(current, revision, cursor, cancellationToken);
            if (await PortalAccount.ReadAsync(Authenticator, cancellationToken) != current || !Session.IsCurrent(current, revision))
            {
                Clear();
                throw new ApplicationException(InternalError.AuthenticationRequired);
            }
            if (cursor != null && result.Continuation == cursor)
                throw new InvalidOperationException("The application cursor did not advance.");
            account = current;
            accountRevision = revision;
            foreach (TCard card in result.Cards)
                if (keys.Add(KeyOf(card))) cards.Add(card);
            continuation = result.Continuation;
            await base.InitializeAsync(cancellationToken: cancellationToken);
        }
        catch (Exception error) when (error is HttpRequestException or System.Text.Json.JsonException or
            InvalidOperationException or ApplicationException)
        {
            Clear();
            SetError("The owned records could not be loaded. Reload or sign in again.");
            await base.InitializeAsync(cancellationToken: cancellationToken);
        }
        finally
        {
            busy = false;
            Revision++;
            OnRefreshRequested();
        }
    }

    private void Clear()
    {
        cards.Clear(); keys.Clear(); account = null; accountRevision = 0; continuation = null;
    }

    public IEnumerator<IViewModel> GetEnumerator()
        => (CurrentAccount ? cards.Cast<IViewModel>() : Enumerable.Empty<IViewModel>()).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
