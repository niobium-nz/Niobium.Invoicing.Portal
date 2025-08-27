using Niobium;
using Niobium.Channel;
using Niobium.Channel.Identity;
using Niobium.Identity;

namespace Niobium.Invoicing.UI
{
    public class BilleeListViewModel(IAuthenticator authenticator, ILoadingStateService loadingStateService, ICommand<LoadCommandParameter, LoadCommandResult<BilleeDomain>> loadCommand, ObjectFactory<BilleeViewModel> viewModelFactory) : UserPartitionedListViewModel<BilleeViewModel, BilleeDomain, Billee>(authenticator, loadingStateService, loadCommand, viewModelFactory)
    {
    }
}
