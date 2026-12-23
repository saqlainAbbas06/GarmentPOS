using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GarmentPOS.App.Helpers;
using GarmentPOS.App.Pages;
using GarmentPOS.Core.Data;

namespace GarmentPOS.App.Views;

/// <summary>Main window: sidebar menu + header + one page at a time.</summary>
public partial class MainWindow : Window
{
    // DELEGATES: each menu item stores a Func that creates its page the first time it is opened
    private readonly Dictionary<string, Func<UserControl>> _factories = new();
    private readonly Dictionary<string, UserControl> _pages = new();
    private readonly Dictionary<string, RadioButton> _navButtons = new();

    public bool LoggedOut { get; private set; }

    public MainWindow()
    {
        InitializeComponent();
        var user = Session.CurrentUser;

        Title = $"{Session.ShopName} - POS & Inventory";
        ShopNameText.Text = Session.ShopName;
        UserNameText.Text = user.FullName;
        UserRoleText.Text = user.Role;
        UserInitial.Text = user.FullName.Length > 0 ? user.FullName[..1].ToUpper() : "?";
        DateText.Text = "📅  " + DateTime.Now.ToString("dddd, dd MMM yyyy");

        // Pages, filtered by role
        AddPage("Dashboard", "🏠", "Dashboard", () => new DashboardPage(Navigate), true);
        AddPage("POS", "🛒", "POS Terminal", () => new PosPage(), true);
        AddPage("Inventory", "📦", "Inventory", () => new InventoryPage(), true);
        AddPage("Customers", "👥", "Customers & Loans", () => new CustomersPage(), true);
        AddPage("Invoices", "🧾", "Invoices & Returns", () => new InvoicesPage(), true);
        AddPage("Cashout", "💵", "Cashout", () => new CashoutPage(), true);
        AddPage("Employees", "🏷", "Employees", () => new EmployeesPage(), user.CanManage);
        AddPage("Reports", "📈", "Reports", () => new ReportsPage(), user.CanManage);
        AddPage("Users", "🔐", "Users", () => new UsersPage(), user.IsAdmin);
        AddPage("Settings", "⚙", "Settings", () => new SettingsPage(ChangeTheme), true);

        UpdateThemeButton();
        Loaded += (_, _) => Navigate("Dashboard");
    }

    private void AddPage(string key, string icon, string text, Func<UserControl> factory, bool allowed)
    {
        if (!allowed) return;
        _factories[key] = factory;
        var button = new RadioButton
        {
            Content = $"{icon}   {text}" + (key == "POS" ? "   (F2)" : ""),
            Tag = text,
            Style = (Style)FindResource("NavButton"),
        };
        button.Click += (_, _) => Navigate(key);
        _navButtons[key] = button;
        NavPanel.Children.Add(button);
    }

    /// <summary>Shows a page. Pages are created once and then reused.</summary>
    public void Navigate(string key)
    {
        if (!_factories.ContainsKey(key)) return;
        Ui.Run(() =>
        {
            if (!_pages.TryGetValue(key, out var page))
            {
                page = _factories[key]();
                _pages[key] = page;
            }
            PageHost.Content = page;
            PageTitle.Text = (string)_navButtons[key].Tag;
            _navButtons[key].IsChecked = true;
            (page as IPage)?.RefreshData();
        });
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F2) { Navigate("POS"); e.Handled = true; }
    }

    private void Theme_Click(object sender, RoutedEventArgs e) => ChangeTheme(Ui.IsLight ? "Dark" : "Light");

    private void ChangeTheme(string name)
    {
        SettingsRepository.Set("Theme", name);
        Ui.SetTheme(name);
        UpdateThemeButton();
    }

    private void UpdateThemeButton() => ThemeButton.Content = Ui.IsLight ? "🌙  Dark Mode" : "☀  Light Mode";

    private void Logout_Click(object sender, RoutedEventArgs e)
    {
        if (!Ui.Confirm("Log out of this session?")) return;
        AuditLog.Write(Session.CurrentUser.UserId, "Logout", Session.CurrentUser.Username);
        LoggedOut = true;
        Close();
    }
}
