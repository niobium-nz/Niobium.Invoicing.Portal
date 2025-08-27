using Niobium;
using Niobium.Channel;
using Niobium.Channel.Identity;
using Niobium.Identity;

namespace Niobium.Invoicing.UI
{
    public class InvoiceListViewModel(IAuthenticator authenticator, ILoadingStateService loadingStateService, ICommand<LoadCommandParameter, LoadCommandResult<InvoiceDomain>> loadCommand, ObjectFactory<InvoiceViewModel> viewModelFactory) : UserPartitionedListViewModel<InvoiceViewModel, InvoiceDomain, Invoice>(authenticator, loadingStateService, loadCommand, viewModelFactory)
    {
    }
}
