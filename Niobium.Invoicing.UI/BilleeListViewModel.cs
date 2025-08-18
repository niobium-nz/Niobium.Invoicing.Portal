using Cod;
using Cod.Channel;
using Cod.Channel.Identity;
using Cod.Identity;

namespace Niobium.Invoicing.UI
{
    public class BilleeListViewModel(IAuthenticator authenticator, ILoadingStateService loadingStateService, ICommand<LoadCommandParameter, LoadCommandResult<BilleeDomain>> loadCommand, ObjectFactory<BilleeViewModel> viewModelFactory) : UserPartitionedListViewModel<BilleeViewModel, BilleeDomain, Billee>(authenticator, loadingStateService, loadCommand, viewModelFactory)
    {
    }
}
