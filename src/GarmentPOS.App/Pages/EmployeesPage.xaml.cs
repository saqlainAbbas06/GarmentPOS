using System.Windows;
using System.Windows.Controls;
using GarmentPOS.App.Dialogs;
using GarmentPOS.App.Helpers;
using GarmentPOS.Core.Data;
using GarmentPOS.Core.Models;

namespace GarmentPOS.App.Pages;

/// <summary>Sales staff and their commission rates, with this month's earnings.</summary>
public partial class EmployeesPage : UserControl, IPage
{
    public EmployeesPage()
    {
        InitializeComponent();
        Ui.UseAutoColumns(CommissionGrid);
        CommissionTitle.Text = $"Commission earned in {DateTime.Today:MMMM yyyy}";
    }

    public void RefreshData()
    {
        EmployeesGrid.ItemsSource = EmployeeRepository.GetAll();
        var monthStart = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        CommissionGrid.ItemsSource = ReportService.Run("Employee Commissions", monthStart, DateTime.Today).DefaultView;
    }

    private void Add_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        if (EditDialogs.EditEmployee(null)) RefreshData();
    });

    private void Edit_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        if (EmployeesGrid.SelectedItem is not Employee emp) { Ui.Error("Select an employee."); return; }
        if (EditDialogs.EditEmployee(emp)) RefreshData();
    });
}
