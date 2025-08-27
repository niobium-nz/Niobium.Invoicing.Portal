using Niobium.Messaging;

namespace Niobium.Invoicing
{
    public class InvoiceIssued(Guid biller, long invoice) : DomainEvent
    {
        public Guid Biller { get; } = biller;

        public long Invoice { get; } = invoice;
    }
}
