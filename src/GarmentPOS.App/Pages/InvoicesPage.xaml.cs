using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GarmentPOS.App.Dialogs;
using GarmentPOS.App.Helpers;
using GarmentPOS.Core.Data;
using GarmentPOS.Core.Models;

namespace GarmentPOS.App.Pages;

/// <summary>Full invoice history, item details, receipt reprint and returns / refunds.</summary>
public partial class InvoicesPage : UserControl, IPage
{
    public InvoicesPage()
    {
        InitializeComponent();
        FromDate.SelectedDate = DateTime.Today.AddDays(-30);
        ToDate.SelectedDate = DateTime.Today;

        if (!Session.CurrentUser.CanManage)
        {
            ReturnButton.Visibility = Visibility.Collapsed;
            ReturnHint.Visibility = Visibility.Visible;
        }
    }

    private DateTime From => FromDate.SelectedDate ?? DateTime.Today;
    private DateTime To => ToDate.SelectedDate ?? DateTime.Today;

    public void RefreshData()
    {
        if (From.Date > To.Date) throw new ArgumentException("'From' date is after 'To' date.");
        var list = InvoiceRepository.Search(From, To, SearchBox.Text);
        InvoicesGrid.ItemsSource = list;
        ReturnsGrid.ItemsSource = InvoiceRepository.GetReturns(From, To);
        SummaryText.Text = $"{list.Count} invoices  ·  gross {Session.Money(list.Sum(i => i.Total))}  ·  " +
                           $"refunded {Session.Money(list.Sum(i => i.RefundedAmount))}  ·  net {Session.Money(list.Sum(i => i.Total - i.RefundedAmount))}";
    }

    private void Search_Click(object sender, RoutedEventArgs e) => Ui.Run(RefreshData);

    private void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Ui.Run(RefreshData);
    }

    private void InvoicesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        ItemsGrid.ItemsSource = InvoicesGrid.SelectedItem is Invoice inv ? InvoiceRepository.GetItems(inv.InvoiceId) : null;

    /// <summary>The selected invoice, re-loaded with all its items.</summary>
    private Invoice? SelectedFull() =>
        InvoicesGrid.SelectedItem is Invoice inv ? InvoiceRepository.Get(inv.InvoiceId) : null;

    private void View_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        if (SelectedFull() is not { } inv) { Ui.Error("Select an invoice."); return; }
        new InvoiceViewWindow(inv).ShowDialog();
    });

    private void Return_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        if (SelectedFull() is not { } inv) { Ui.Error("Select an invoice."); return; }
        if (inv.Status == InvoiceStatus.Returned) { Ui.Info("Everything on this invoice has already been returned."); return; }
        if (new ReturnWindow(inv).ShowDialog() == true) RefreshData();
    });
}
