using MVC.Business;
using MVC.Models;

namespace MVC.Data
{
    public class EFRepositoryAPINoSQL : EFRepositoryAPI<ApplicationDbContextNoSQL>
    {
        public EFRepositoryAPINoSQL(
            ApplicationDbContextNoSQL context,
            EventHubController eventHub,
            ServiceBusController serviceBus,
            BlobController blob)
            : base(context, eventHub, serviceBus, blob) { }
    }
}