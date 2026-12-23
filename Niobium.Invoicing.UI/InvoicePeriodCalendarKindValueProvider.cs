using Niobium.Channel;

namespace Niobium.Invoicing.UI
{
    public class InvoicePeriodCalendarKindValueProvider : EditModeValueProvider<InvoiceEditViewModel>
    {
        public override object? GetValue(InvoiceEditViewModel viewModel, string field, string setting)
        {
            if (field == nameof(InvoiceEditViewModel.InvoicePeriod) && setting == nameof(EditDateTimeProperty.GetCalendarKind))
            {
                switch (viewModel.InvoiceCycle)
                {
                    case InvoiceCycle.Once:
                    case InvoiceCycle.Daily:
                        return CalendarKind.Day;
                    case InvoiceCycle.Monthly:
                        return CalendarKind.Month;
                    case InvoiceCycle.Anually:
                        return CalendarKind.Year;
                    default:
                        break;
                }
            }

            return null;
        }
    }
}
