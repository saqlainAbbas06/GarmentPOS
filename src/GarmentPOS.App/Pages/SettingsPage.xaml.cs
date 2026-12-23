using System.Windows;
using System.Windows.Controls;
using GarmentPOS.App.Dialogs;
using GarmentPOS.App.Helpers;
using GarmentPOS.Core.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Win32;

namespace GarmentPOS.App.Pages;

/// <summary>Shop details, theme, password and local database backup.</summary>
public partial class SettingsPage : UserControl, IPage
{
    private readonly Action<string> _changeTheme;   // delegate from the main window
    private bool _loading;

    public SettingsPage(Action<string> changeTheme)
    {
        InitializeComponent();
        _changeTheme = changeTheme;

        var isAdmin = Session.CurrentUser.IsAdmin;
        ShopForm.IsEnabled = isAdmin;
        SaveShopButton.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
        BackupButton.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;

        var cs = new SqlConnectionStringBuilder(Db.ConnectionString);
        DbInfoText.Text = $"Server: {cs.DataSource}\nDatabase: {cs.InitialCatalog}\nFully offline - no internet needed.";
    }

    public void RefreshData()
    {
        _loading = true;
        ShopNameBox.Text = SettingsRepository.Get("ShopName");
        AddressBox.Text = SettingsRepository.Get("ShopAddress");
        PhoneBox.Text = SettingsRepository.Get("ShopPhone");
        CurrencyBox.Text = SettingsRepository.Get("Currency", "Rs.");
        DarkRadio.IsChecked = !Ui.IsLight;
        LightRadio.IsChecked = Ui.IsLight;
        _loading = false;
    }

    private void Theme_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading || !IsInitialized) return;
        _changeTheme(LightRadio.IsChecked == true ? "Light" : "Dark");
    }

    private void SaveShop_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        if (string.IsNullOrWhiteSpace(ShopNameBox.Text)) throw new ArgumentException("Shop name is required.");
        SettingsRepository.Set("ShopName", ShopNameBox.Text.Trim());
        SettingsRepository.Set("ShopAddress", AddressBox.Text.Trim());
        SettingsRepository.Set("ShopPhone", PhoneBox.Text.Trim());
        SettingsRepository.Set("Currency", CurrencyBox.Text.Trim());
        Session.Settings.Reload();
        AuditLog.Write(Session.CurrentUser.UserId, "Settings Saved", "Shop details");
        Ui.Info("Saved. The shop name in the title bar updates at next login.");
    });

    private void ChangePassword_Click(object sender, RoutedEventArgs e) =>
        Ui.Run(() => EditDialogs.ChangePassword(Session.CurrentUser, requireCurrent: true));

    /// <summary>
    /// MULTITHREADING (Lab 11): the backup can take a few seconds, so it runs on a ThreadPool thread.
    /// Dispatcher.Invoke is used to come back to the UI thread to show the result.
    /// </summary>
    private void Backup_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "SQL Server backup|*.bak", FileName = $"GarmentPOS-{DateTime.Now:yyyyMMdd-HHmm}.bak" };
        if (dlg.ShowDialog() != true) return;

        var path = dlg.FileName;
        var userId = Session.CurrentUser.UserId;
        BackupButton.IsEnabled = false;
        BackupStatus.Text = "Backing up…";

        ThreadPool.QueueUserWorkItem(_ =>
        {
            string message;
            try
            {
                DbMaintenance.Backup(path);
                AuditLog.Write(userId, "Backup", path);
                message = "Backup saved to:\n" + path;
            }
            catch (Exception ex) { message = "Backup failed:\n" + ex.Message; }

            Dispatcher.Invoke(() =>   // back on the UI thread
            {
                BackupButton.IsEnabled = true;
                BackupStatus.Text = "";
                Ui.Info(message);
            });
        });
    }
}
