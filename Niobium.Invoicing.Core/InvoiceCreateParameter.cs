namespace Niobium.Invoicing
{
    public class InvoiceCreateParameter
    {
        public required Invoice Invoice { get; set; }

        public required List<InvoiceItem> InvoiceItems { get; set; }
    }
}
