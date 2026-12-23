using System.Windows;
using System.Windows.Controls;
using GarmentPOS.App.Helpers;
using GarmentPOS.Core.Data;
using GarmentPOS.Core.Models;

namespace GarmentPOS.App.Pages;

/// <summary>End-of-shift cashout: what the drawer should hold vs. what was counted.</summary>
public partial class CashoutPage : UserControl, IPage
{
    /// <summary>One line in the summary list (shown with a DataTemplate).</summary>
    public record Figure(string Caption, string Value);

    private CashoutSummary? _summary;

    public CashoutPage()
    {
        InitializeComponent();
        Ui.UseAutoColumns(HistoryGrid);
        HistoryTitle.Text = Session.CurrentUser.CanManage
            ? "Cashout history - all cashiers (last 60 days)"
            : "Your cashout history (last 60 days)";
    }

    public void RefreshData()
    {
        var user = Session.CurrentUser;
        var from = CashoutService.LastCashoutTime(user.UserId);
        _summary = CashoutService.Summarize(user.UserId, from, DateTime.Now);
        PeriodText.Text = $"{user.FullName}  ·  since {from:dd-MMM hh:mm tt}  →  now";

        FiguresList.ItemsSource = new List<Figure>
        {
            new("Invoices", _summary.InvoiceCount.ToString()),
            new("Gross sales", Session.Money(_summary.GrossSales)),
            new("Discounts given", Session.Money(_summary.Discounts)),
            new("Cash taken for sales", Session.Money(_summary.CashSales)),
            new("Card payments", Session.Money(_summary.CardSales)),
            new("Sold on credit (loans)", Session.Money(_summary.CreditSales)),
            new("Loan repayments received", Session.Money(_summary.LoanPayments)),
            new("Cash refunds paid out", "- " + Session.Money(_summary.CashRefunds)),
            new("Commissions earned by staff", Session.Money(_summary.Commissions)),
        };

        HistoryGrid.ItemsSource = CashoutService.History(DateTime.Today.AddDays(-60), DateTime.Today, user.CanManage ? null : user.UserId).DefaultView;
        UpdateExpected();
    }

    private void Amount_Changed(object sender, TextChangedEventArgs e) => UpdateExpected();

    private void UpdateExpected()
    {
        if (_summary == null) return;
        _summary.OpeningFloat = Ui.TryDecimal(FloatBox.Text);
        ExpectedText.Text = Session.Money(_summary.ExpectedCash);

        var diff = Ui.TryDecimal(CountedBox.Text) - _summary.ExpectedCash;
        DifferenceText.Text = diff == 0 ? "Balanced ✔" : diff > 0 ? $"Over by {Session.Money(diff)}" : $"Short by {Session.Money(-diff)}";
        // SetResourceReference = DynamicResource in code, so the colour also follows Dark / Light mode
        DifferenceText.SetResourceReference(TextBlock.ForegroundProperty, diff == 0 ? "SuccessBrush" : "DangerBrush");
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => Ui.Run(RefreshData);

    private void Save_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        if (_summary == null) return;
        var openingFloat = Ui.ReadDecimal(FloatBox, "Opening float");
        var counted = Ui.ReadDecimal(CountedBox, "Cash counted");

        // Re-read the figures right now so nothing that happened since the screen was opened is lost
        var latest = CashoutService.Summarize(Session.CurrentUser.UserId, _summary.FromTime, DateTime.Now);
        latest.OpeningFloat = openingFloat;
        if (latest.ExpectedCash != _summary.ExpectedCash || latest.InvoiceCount != _summary.InvoiceCount)
        {
            RefreshData();
            Ui.Info("New transactions happened since this screen was opened. Figures were refreshed - please re-check the count.");
            return;
        }
        _summary = latest;

        if (_summary.InvoiceCount == 0 && _summary.LoanPayments == 0 && _summary.CashRefunds == 0 &&
            !Ui.Confirm("There were no transactions in this shift. Save the cashout anyway?")) return;
        var diff = counted - _summary.ExpectedCash;
        if (diff != 0 && !Ui.Confirm($"The drawer is {(diff > 0 ? "over" : "short")} by {Session.Money(Math.Abs(diff))}. Save anyway?")) return;

        CashoutService.Save(_summary, counted, NotesBox.Text.Trim(), Session.CurrentUser);
        Ui.Info("Cashout saved. A new shift starts now.");
        CountedBox.Text = "0";
        NotesBox.Clear();
        RefreshData();
    });
}
