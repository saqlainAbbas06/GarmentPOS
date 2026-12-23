using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using GarmentPOS.App.Helpers;
using GarmentPOS.App.Views;
using GarmentPOS.Core.Data;

namespace GarmentPOS.App;

/// <summary>Start-up: create the database → Login → Main window → (logout) → Login again ...</summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Any error we forgot to catch is shown as a message instead of crashing the app
        DispatcherUnhandledException += (_, args) =>
        {
            Ui.Error("Unexpected error:\n" + args.Exception.Message);
            args.Handled = true;
        };

        LoadConnectionString();

        try
        {
            DbInitializer.EnsureCreated();   // creates the local database, tables and sample data on first run
            Session.LoadSettings();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Could not open the local SQL Server database.\n\n" + ex.Message +
                "\n\nMake sure SQL Server Express LocalDB is installed (it comes with Visual Studio's " +
                "'.NET desktop development' workload).\nYou can change the connection string in appsettings.json.",
                "Database not available", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
            return;
        }

        while (true)
        {
            var login = new LoginWindow();
            if (login.ShowDialog() != true || login.LoggedInUser is null) break;
            Session.CurrentUser = login.LoggedInUser;

            var main = new MainWindow();
            main.ShowDialog();
            if (!main.LoggedOut) break;
        }
        Shutdown();
    }

    private static void LoadConnectionString()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        if (!File.Exists(path)) return;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.TryGetProperty("ConnectionString", out var cs) && !string.IsNullOrWhiteSpace(cs.GetString()))
                Db.ConnectionString = cs.GetString()!;
        }
        catch (JsonException) { /* keep the default connection string */ }
    }
}
