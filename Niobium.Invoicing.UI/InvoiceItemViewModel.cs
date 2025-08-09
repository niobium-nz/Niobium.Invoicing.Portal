using Cod.Channel;
using Cod.Finance;
using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace Niobium.Invoicing.UI
{
    public class InvoiceItemViewModel(InvoiceItem item, string culture) : BaseViewModel
    {
        public InvoiceItem Entity => item;

        [Display(Name = "Subject")]
        [EditMode(IsRequired = true)]
        public string? Subject
        {
            get => Entity.Subject;
            set { Entity.Subject = value ?? string.Empty; }
        }

        [Display(Name = "Description")]
        [EditMode(IsRequired = true)]
        public string? Description
        {
            get => Entity.Description;
            set { Entity.Description = value ?? string.Empty; }
        }

        [Display(Name = "Unit Price")]
        [EditMode(IsRequired = true, Control = PropertyControl.NumberField)]
        public double UnitPrice
        {
            get => new Amount(Entity.UnitPriceCents, Entity.UnitPriceCurrency);
            set => Entity.UnitPriceCents = new Amount(value, Entity.UnitPriceCurrency).Cents;
        }

        [Display(Name = "Quantity")]
        [EditMode(IsRequired = true, Control = PropertyControl.NumberField)]
        public ushort Quantity
        {
            get => (ushort)Entity.Quantity;
            set => Entity.Quantity = value;
        }

        [Display(Name = "Line Total")]
        [EditMode(Control = PropertyControl.Label)]
        public string LineTotal => Entity.ToDisplayLineTotal();

        public override bool IsBusy => false;

        public CultureInfo Culture => Currency.GetCulture(culture);
    }
}
