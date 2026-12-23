using System.Windows;
using GarmentPOS.App.Helpers;
using GarmentPOS.Core.Models;

namespace GarmentPOS.App.Dialogs;

/// <summary>Read-only invoice details with a print button.</summary>
public partial class InvoiceViewWindow : Window
{
    private readonly Invoice _invoice;

    public InvoiceViewWindow(Invoice inv)
    {
        InitializeComponent();
        Owner = Ui.ActiveWindow();
        _invoice = inv;
        Title = Heading.Text = $"Invoice {inv.InvoiceNo}   ·   {inv.Status}";

        LeftText.Text = $"Date: {inv.InvoiceDate:dd-MMM-yyyy hh:mm tt}\n" +
                        $"Customer: {inv.CustomerName}\n" +
                        $"Cashier: {inv.CashierName}\n" +
                        $"Salesperson: {(inv.EmployeeName == "" ? "-" : inv.EmployeeName)}";
        RightText.Text = $"Subtotal {Session.Money(inv.SubTotal)}   ·   Discount {Session.Money(inv.Discount)}\n" +
                         $"Paid {Session.Money(inv.AmountPaid)} by {inv.PaymentMethod}\n" +
                         $"On credit {Session.Money(inv.CreditAmount)}   ·   Change {Session.Money(inv.ChangeGiven)}\n" +
                         $"Commission {Session.Money(inv.Commission)} ({inv.CommissionRate:0.##}%)   ·   Refunded {Session.Money(inv.RefundedAmount)}";
        TotalText.Text = "TOTAL  " + Session.Money(inv.Total);
        ItemsGrid.ItemsSource = inv.Items;
    }

    private void Print_Click(object sender, RoutedEventArgs e) => ReceiptPrinter.Show(_invoice);
}
