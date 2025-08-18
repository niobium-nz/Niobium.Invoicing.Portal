using Cod;
using Cod.Channel;
using Cod.Channel.Identity;
using Cod.Identity;

namespace Niobium.Invoicing.UI
{
    public class InvoiceListViewModel(IAuthenticator authenticator, ILoadingStateService loadingStateService, ICommand<LoadCommandParameter, LoadCommandResult<InvoiceDomain>> loadCommand, ObjectFactory<InvoiceViewModel> viewModelFactory) : UserPartitionedListViewModel<InvoiceViewModel, InvoiceDomain, Invoice>(authenticator, loadingStateService, loadCommand, viewModelFactory)
    {
    }
}
