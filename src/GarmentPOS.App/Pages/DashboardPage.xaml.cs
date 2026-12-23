using System.ComponentModel;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using GarmentPOS.App.Helpers;
using GarmentPOS.Core.Data;
using GarmentPOS.Core.Models;

namespace GarmentPOS.App.Pages;

/// <summary>
/// Home screen with today's figures.
/// MULTITHREADING (Lab 11): the numbers are loaded with a BackgroundWorker,
/// so the window stays responsive while the database is queried.
/// </summary>
public partial class DashboardPage : UserControl, IPage
{
    private readonly Action<string> _navigate;   // delegate given by the main window
    private readonly BackgroundWorker _worker = new();

    // Everything the worker loads, passed back to the UI thread in one object
    private record DashboardData(DashboardStats Stats, DataTable Recent, DataTable LowStock);

    public DashboardPage(Action<string> navigate)
    {
        InitializeComponent();
        _navigate = navigate;
        Ui.UseAutoColumns(RecentGrid);
        Ui.UseAutoColumns(LowStockGrid, "Category", "Gender", "Reorder Level");

        // 1) runs on a background thread: only database work here, no UI controls
        _worker.DoWork += (_, e) =>
        {
            var low = ReportService.Run("Low Stock Items", DateTime.Today, DateTime.Today);
            e.Result = new DashboardData(ReportService.Dashboard(), ReportService.RecentInvoices(), low);
        };

        // 2) runs back on the UI thread when the work is finished
        _worker.RunWorkerCompleted += (_, e) =>
        {
            LoadingText.Text = "";
            if (e.Error != null) { Ui.Error("Could not load the dashboard:\n" + e.Error.Message); return; }
            Show((DashboardData)e.Result!);
        };
    }

    public void RefreshData()
    {
        if (_worker.IsBusy) return;
        LoadingText.Text = "Loading…";
        _worker.RunWorkerAsync();
    }

    private void Show(DashboardData d)
    {
        var s = d.Stats;
        TodaySales.Value = Session.Money(s.TodaySales);
        TodayInvoices.Value = s.TodayInvoices.ToString();
        TodayItems.Value = s.TodayItems.ToString();
        MonthSales.Value = Session.Money(s.MonthSales);
        Products.Value = s.ProductCount.ToString();
        Units.Value = s.StockUnits.ToString("N0");
        LowStock.Value = s.LowStockCount.ToString();
        Loans.Value = Session.Money(s.OutstandingLoans);

        RecentGrid.ItemsSource = d.Recent.DefaultView;
        LowStockGrid.ItemsSource = d.LowStock.DefaultView;
    }

    private void NewSale_Click(object sender, RoutedEventArgs e) => _navigate("POS");
    private void Inventory_Click(object sender, RoutedEventArgs e) => _navigate("Inventory");
    private void Invoices_Click(object sender, RoutedEventArgs e) => _navigate("Invoices");
    private void Cashout_Click(object sender, RoutedEventArgs e) => _navigate("Cashout");
    private void Refresh_Click(object sender, RoutedEventArgs e) => RefreshData();
}
