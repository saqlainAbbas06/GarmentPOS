using System.Data;
using System.Windows;
using System.Windows.Controls;
using GarmentPOS.App.Helpers;
using GarmentPOS.Core.Data;
using Microsoft.Win32;

namespace GarmentPOS.App.Pages;

/// <summary>Business reports with date range and CSV export.</summary>
public partial class ReportsPage : UserControl, IPage
{
    private DataTable? _current;
    private bool _ready;

    public ReportsPage()
    {
        InitializeComponent();
        Ui.UseAutoColumns(ReportGrid);
        ReportCombo.ItemsSource = ReportService.ReportNames;
        ReportCombo.SelectedIndex = 0;
        FromDate.SelectedDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        ToDate.SelectedDate = DateTime.Today;
        _ready = true;
    }

    private DateTime From => FromDate.SelectedDate ?? DateTime.Today;
    private DateTime To => ToDate.SelectedDate ?? DateTime.Today;

    public void RefreshData() => _ = RunReportAsync();

    /// <summary>
    /// MULTITHREADING: Task.Run runs the SQL query on a thread-pool thread,
    /// "await" comes back to the UI thread to show the result. The window never freezes.
    /// </summary>
    private async Task RunReportAsync()
    {
        if (From.Date > To.Date) { Ui.Error("'From' date is after 'To' date."); return; }
        var name = (string)ReportCombo.SelectedItem;
        var (from, to) = (From, To);
        LoadingText.Text = "Running…";
        try
        {
            _current = await Task.Run(() => ReportService.Run(name, from, to));
            ReportGrid.ItemsSource = _current.DefaultView;
            ShowTotals(_current);
        }
        catch (Exception ex) { Ui.Error("Could not run the report:\n" + ex.Message); }
        finally { LoadingText.Text = ""; }
    }

    /// <summary>LINQ over the DataTable: sum every money column for a quick totals line.</summary>
    private void ShowTotals(DataTable table)
    {
        var parts = table.Columns.Cast<DataColumn>()
            .Where(c => c.DataType == typeof(decimal) && !c.ColumnName.Contains('%'))
            .Select(c => $"{c.ColumnName}: {table.AsEnumerable().Sum(r => r.IsNull(c) ? 0m : r.Field<decimal>(c)):N2}");
        TotalsText.Text = $"{table.Rows.Count} rows   " + string.Join("   ·   ", parts);
    }

    private void Report_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_ready) RefreshData();
    }

    private void Run_Click(object sender, RoutedEventArgs e) => RefreshData();

    private void Today_Click(object sender, RoutedEventArgs e)
    {
        FromDate.SelectedDate = ToDate.SelectedDate = DateTime.Today;
        RefreshData();
    }

    private void Month_Click(object sender, RoutedEventArgs e)
    {
        FromDate.SelectedDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        ToDate.SelectedDate = DateTime.Today;
        RefreshData();
    }

    private void Export_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        if (_current == null || _current.Rows.Count == 0) { Ui.Error("Run a report with data first."); return; }
        var dlg = new SaveFileDialog
        {
            Filter = "CSV (Excel) files|*.csv",
            FileName = $"{ReportCombo.SelectedItem} {From:yyyy-MM-dd} to {To:yyyy-MM-dd}.csv".Replace("/", "-").Replace("&", "and"),
        };
        if (dlg.ShowDialog() != true) return;
        ReportService.ExportCsv(_current, dlg.FileName);
        Ui.Info("Report exported:\n" + dlg.FileName);
    });
}
