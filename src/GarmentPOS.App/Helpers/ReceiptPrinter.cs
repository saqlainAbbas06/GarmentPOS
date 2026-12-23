using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using GarmentPOS.Core.Models;

namespace GarmentPOS.App.Helpers;

/// <summary>
/// Builds an 80 mm-style receipt as a WPF FlowDocument, shows it in a preview window
/// and prints it (works with any printer, incl. "Microsoft Print to PDF").
/// </summary>
public static class ReceiptPrinter
{
    public static void Show(Invoice invoice)
    {
        var doc = Build(invoice);

        var print = new Button { Content = "🖨  Print", Width = 120, Style = (Style)Application.Current.FindResource("PrimaryButton") };
        var bottom = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(8) };
        bottom.Children.Add(print);

        var panel = new DockPanel();
        DockPanel.SetDock(bottom, Dock.Bottom);
        panel.Children.Add(bottom);
        panel.Children.Add(new FlowDocumentScrollViewer { Document = doc, Background = Brushes.White });

        var window = new Window
        {
            Title = "Receipt " + invoice.InvoiceNo, Width = 420, Height = 720, Content = panel,
            Owner = Ui.ActiveWindow(), WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (Brush)Application.Current.FindResource("BackBrush"),
        };
        print.Click += (_, _) => Ui.Run(() => Print(doc, invoice.InvoiceNo));
        window.ShowDialog();
    }

    private static void Print(FlowDocument doc, string name)
    {
        var dialog = new PrintDialog();
        if (dialog.ShowDialog() != true) return;
        dialog.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, name);
    }

    private static FlowDocument Build(Invoice inv)
    {
        var doc = new FlowDocument
        {
            PageWidth = 300, PagePadding = new Thickness(12), ColumnWidth = 300,
            FontFamily = new FontFamily("Consolas"), FontSize = 11, Foreground = Brushes.Black, Background = Brushes.White,
        };

        void Center(string text, double size = 11, bool bold = false) =>
            doc.Blocks.Add(new Paragraph(new Run(text)) { TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 1, 0, 1),
                FontSize = size, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal });

        // "left ........ right" line, made with a 2-column table
        var table = new Table();
        void Pair(string left, string right, bool bold = false)
        {
            if (table.RowGroups.Count == 0) { table.Columns.Add(new TableColumn()); table.Columns.Add(new TableColumn()); table.RowGroups.Add(new TableRowGroup()); }
            var row = new TableRow { FontWeight = bold ? FontWeights.Bold : FontWeights.Normal };
            row.Cells.Add(new TableCell(new Paragraph(new Run(left))));
            row.Cells.Add(new TableCell(new Paragraph(new Run(right)) { TextAlignment = TextAlignment.Right }));
            table.RowGroups[0].Rows.Add(row);
        }
        void Line()
        {
            if (table.RowGroups.Count > 0) { doc.Blocks.Add(table); table = new Table(); }
            doc.Blocks.Add(new Paragraph(new Run(new string('-', 40))) { Margin = new Thickness(0, 2, 0, 2) });
        }

        Center(Session.ShopName, 15, true);
        Center(Session.Settings["ShopAddress"]);
        Center("Ph: " + Session.Settings["ShopPhone"]);
        Line();
        Pair("Invoice:", inv.InvoiceNo);
        Pair("Date:", inv.InvoiceDate.ToString("dd-MMM-yyyy hh:mm tt"));
        Pair("Cashier:", inv.CashierName);
        Pair("Customer:", inv.CustomerName);
        if (!string.IsNullOrEmpty(inv.EmployeeName)) Pair("Salesperson:", inv.EmployeeName);
        Line();
        foreach (var it in inv.Items)
        {
            Pair(it.ProductName + (string.IsNullOrEmpty(it.Size) ? "" : $" ({it.Size})"), "");
            Pair($"  {it.Quantity} x {it.UnitPrice:N2}", it.LineTotal.ToString("N2"));
            if (it.ReturnedQty > 0) Pair($"  returned {it.ReturnedQty}", "");
        }
        Line();
        Pair("Subtotal", inv.SubTotal.ToString("N2"));
        if (inv.Discount > 0) Pair("Discount", "-" + inv.Discount.ToString("N2"));
        Pair("TOTAL", $"{Session.Currency} {inv.Total:N2}", bold: true);
        Pair($"Paid ({inv.PaymentMethod})", inv.AmountPaid.ToString("N2"));
        if (inv.ChangeGiven > 0) Pair("Change", inv.ChangeGiven.ToString("N2"));
        if (inv.CreditAmount > 0) Pair("On credit (loan)", inv.CreditAmount.ToString("N2"), bold: true);
        if (inv.RefundedAmount > 0) Pair("Refunded", inv.RefundedAmount.ToString("N2"));
        Line();
        Center("Thank you for shopping with us!");
        Center("Exchange within 7 days with receipt.");
        return doc;
    }
}
