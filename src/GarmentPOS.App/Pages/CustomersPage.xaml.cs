using System.Windows;
using System.Windows.Controls;
using GarmentPOS.App.Dialogs;
using GarmentPOS.App.Helpers;
using GarmentPOS.Core.Data;
using GarmentPOS.Core.Models;

namespace GarmentPOS.App.Pages;

/// <summary>Walk-in and registered customers with their credit (loan) ledger.</summary>
public partial class CustomersPage : UserControl, IPage
{
    private List<Customer> _all = new();

    public CustomersPage()
    {
        InitializeComponent();
        if (!Session.CurrentUser.CanManage) AddLoanButton.Visibility = Visibility.Collapsed;
    }

    public void RefreshData()
    {
        _all = CustomerRepository.GetAll();
        ApplyFilter();
    }

    private void Filter_Changed(object sender, RoutedEventArgs e) => ApplyFilter();

    private void ApplyFilter()
    {
        var text = SearchBox.Text.Trim();
        var list = _all
            .Where(c => text.Length == 0 || c.Name.Contains(text, StringComparison.OrdinalIgnoreCase) || c.Phone.Contains(text))
            .Where(c => OwingCheck.IsChecked != true || c.Balance > 0)
            .ToList();
        CustomersGrid.ItemsSource = list;
        SummaryText.Text = $"{_all.Count(c => !c.IsWalkIn)} registered customers  ·  {_all.Count(c => c.Balance > 0)} owe money  ·  " +
                           $"total outstanding {Session.Money(_all.Sum(c => c.Balance))}";
        ShowLedger();
    }

    private Customer? Selected => CustomersGrid.SelectedItem as Customer;

    private void CustomersGrid_SelectionChanged(object sender, SelectionChangedEventArgs e) => ShowLedger();

    private void ShowLedger()
    {
        if (Selected is not { IsWalkIn: false } c)
        {
            LedgerTitle.Text = "Loan ledger - select a registered customer";
            LedgerGrid.ItemsSource = null;
            return;
        }
        LedgerTitle.Text = $"Loan ledger - {c.Name}   (balance {Session.Money(c.Balance)})";
        LedgerGrid.ItemsSource = CustomerRepository.GetLedger(c.CustomerId);
    }

    private void Register_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        if (EditDialogs.EditCustomer(null) != null) RefreshData();
    });

    private void Edit_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        if (Selected is not { IsWalkIn: false } c) { Ui.Error("Select a registered customer."); return; }
        if (EditDialogs.EditCustomer(c) != null) RefreshData();
    });

    private void Payment_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        if (Selected is not { IsWalkIn: false } c) { Ui.Error("Select a registered customer."); return; }
        if (c.Balance <= 0) { Ui.Info($"{c.Name} does not owe anything."); return; }
        if (EditDialogs.AskAmount("Receive loan payment", $"Amount paid (owes {c.Balance:N2})", 0.01m, c.Balance, c.Balance) is not { } r) return;

        CustomerRepository.RecordPayment(c.CustomerId, r.Amount, r.Note, Session.CurrentUser.UserId);
        Ui.Info($"Payment of {Session.Money(r.Amount)} recorded.\nRemaining balance: {Session.Money(c.Balance - r.Amount)}");
        RefreshData();
    });

    private void AddLoan_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        if (Selected is not { IsWalkIn: false } c) { Ui.Error("Select a registered customer."); return; }
        if (EditDialogs.AskAmount("Add old / manual loan", "Amount owed", 0.01m, 100_000_000) is not { } r) return;
        CustomerRepository.AddOpeningBalance(c.CustomerId, r.Amount, r.Note, Session.CurrentUser.UserId);
        RefreshData();
    });
}
