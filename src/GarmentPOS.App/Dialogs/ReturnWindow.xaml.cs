using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using GarmentPOS.App.Helpers;
using GarmentPOS.Core.Data;
using GarmentPOS.Core.Models;
using GarmentPOS.Core.Services;

namespace GarmentPOS.App.Dialogs;

/// <summary>Pick items and quantities to return from an invoice; stock and customer balance are updated.</summary>
public partial class ReturnWindow : Window
{
    /// <summary>One row of the grid (only ReturnQty can be edited).</summary>
    public class ReturnRow
    {
        public int ItemId { get; set; }
        public string Product { get; set; } = "";
        public string Size { get; set; } = "";
        public decimal Price { get; set; }
        public int Sold { get; set; }
        public int AlreadyReturned { get; set; }
        public int ReturnQty { get; set; }
    }

    private readonly Invoice _invoice;
    private readonly List<ReturnRow> _rows;

    public ReturnWindow(Invoice invoice)
    {
        InitializeComponent();
        Owner = Ui.ActiveWindow();
        _invoice = invoice;
        Title = Heading.Text = $"Return items - {invoice.InvoiceNo}";
        InfoText.Text = $"Customer: {invoice.CustomerName}   ·   Paid by {invoice.PaymentMethod}   ·   Total {Session.Money(invoice.Total)}" +
                        (invoice.Discount > 0 ? $"  (discount {Session.Money(invoice.Discount)} is shared across items)" : "");

        // LINQ: turn invoice items into grid rows
        _rows = invoice.Items.Select(it => new ReturnRow
        {
            ItemId = it.InvoiceItemId, Product = it.ProductName, Size = it.Size, Price = it.UnitPrice,
            Sold = it.Quantity, AlreadyReturned = it.ReturnedQty,
        }).ToList();
        ItemsGrid.ItemsSource = _rows;
        UpdateRefund();
    }

    private void ItemsGrid_CellEditEnding(object? sender, DataGridCellEditEndingEventArgs e) =>
        Dispatcher.InvokeAsync(UpdateRefund, DispatcherPriority.Background);   // after the new value is saved

    private void UpdateRefund()
    {
        var refund = _rows.Sum(r => PosCalculator.RefundForLine(r.Price, r.ReturnQty, _invoice.SubTotal, _invoice.Total));
        RefundText.Text = "Refund: " + Session.Money(refund);
    }

    private void Process_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        ItemsGrid.CommitEdit();
        var lines = _rows.Where(r => r.ReturnQty != 0)
                         .Select(r => new ReturnLine { InvoiceItemId = r.ItemId, Quantity = r.ReturnQty })
                         .ToList();
        if (lines.Any(l => l.Quantity < 0)) throw new ArgumentException("Return quantity cannot be negative.");
        if (string.IsNullOrWhiteSpace(ReasonBox.Text)) throw new ArgumentException("Please enter a reason for the return.");
        if (!Ui.Confirm("Process this return? Items will go back into stock.")) return;

        var r = ReturnService.ProcessReturn(_invoice.InvoiceId, lines, ReasonBox.Text.Trim(), Session.CurrentUser);
        var msg = $"Return saved. Refund {Session.Money(r.RefundAmount)}";
        if (r.CreditAdjusted > 0) msg += $"\n• {Session.Money(r.CreditAdjusted)} taken off the customer's loan";
        if (r.CashRefund > 0) msg += $"\n• Give back {Session.Money(r.CashRefund)} in cash";
        Ui.Info(msg);
        DialogResult = true;
    });
}
