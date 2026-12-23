using System.Windows.Controls;
using GarmentPOS.App.Helpers;
using GarmentPOS.Core.Data;
using GarmentPOS.Core.Models;

namespace GarmentPOS.App.Dialogs;

/// <summary>All small add / edit forms. Each method builds its inputs and shows a <see cref="FormDialog"/>.</summary>
public static class EditDialogs
{
    // small helpers so each form stays short
    private static TextBox Box(string text = "", string hint = "")
    {
        var box = new TextBox { Text = text };
        Hint.SetText(box, hint);
        return box;
    }

    private static ComboBox Combo(IEnumerable<object> items, object? selected)
    {
        var combo = new ComboBox { ItemsSource = items.ToList(), SelectedItem = selected };
        if (combo.SelectedIndex < 0) combo.SelectedIndex = 0;
        return combo;
    }

    public static bool EditProduct(Product? product, int? defaultCategoryId = null)
    {
        var p = product ?? new Product { CategoryId = defaultCategoryId ?? 0, ReorderLevel = 5 };
        var categories = ProductRepository.GetCategories();

        var code = Box(p.Code); var name = Box(p.Name); var size = Box(p.Size, "e.g. S, M, L, 3 m, Free"); var color = Box(p.Color);
        var category = Combo(categories, categories.FirstOrDefault(c => c.CategoryId == p.CategoryId));
        var gender = Combo(Genders.All, p.Gender);
        var cost = Box(p.CostPrice.ToString("0.##")); var sale = Box(p.SalePrice.ToString("0.##"));
        var qty = Box(p.Quantity.ToString()); var reorder = Box(p.ReorderLevel.ToString());

        var dlg = new FormDialog(product == null ? "Add product" : "Edit product");
        dlg.AddField("Code", code); dlg.AddField("Name", name); dlg.AddField("Category", category);
        dlg.AddField("For", gender); dlg.AddField("Size", size); dlg.AddField("Colour", color);
        dlg.AddField("Cost price", cost); dlg.AddField("Sale price", sale);
        dlg.AddField("Quantity in stock", qty); dlg.AddField("Reorder level", reorder);

        dlg.OnSave = () =>
        {
            p.Code = code.Text; p.Name = name.Text; p.Size = size.Text; p.Color = color.Text;
            p.CategoryId = (category.SelectedItem as Category)?.CategoryId ?? throw new ArgumentException("Choose a category.");
            p.Gender = (string)gender.SelectedItem;
            p.CostPrice = Ui.ReadDecimal(cost, "Cost price", 0, 10_000_000);
            p.SalePrice = Ui.ReadDecimal(sale, "Sale price", 0, 10_000_000);
            p.Quantity = Ui.ReadInt(qty, "Quantity");
            p.ReorderLevel = Ui.ReadInt(reorder, "Reorder level", 0, 100_000);
            if (p.SalePrice < p.CostPrice && !Ui.Confirm("Sale price is lower than cost price. Save anyway?")) return false;

            if (p.ProductId == 0) ProductRepository.Add(p, Session.CurrentUser.UserId);
            else ProductRepository.Update(p, Session.CurrentUser.UserId);
            return true;
        };
        return dlg.ShowDialog() == true;
    }

    public static bool EditEmployee(Employee? employee)
    {
        var e = employee ?? new Employee();
        var name = Box(e.Name); var phone = Box(e.Phone); var rate = Box(e.CommissionRate.ToString("0.##"));
        var hired = new DatePicker { SelectedDate = e.HiredOn == default ? DateTime.Today : e.HiredOn, Width = double.NaN };
        var active = new CheckBox { Content = "Active", IsChecked = e.IsActive };

        var dlg = new FormDialog(employee == null ? "Add employee" : "Edit employee");
        dlg.AddField("Name", name); dlg.AddField("Phone", phone); dlg.AddField("Commission %", rate);
        dlg.AddField("Hired on", hired); dlg.AddField("", active);

        dlg.OnSave = () =>
        {
            e.Name = name.Text; e.Phone = phone.Text;
            e.CommissionRate = Ui.ReadDecimal(rate, "Commission %", 0, 100);
            e.HiredOn = hired.SelectedDate ?? DateTime.Today;
            e.IsActive = active.IsChecked == true;
            if (e.EmployeeId == 0) EmployeeRepository.Add(e, Session.CurrentUser.UserId);
            else EmployeeRepository.Update(e, Session.CurrentUser.UserId);
            return true;
        };
        return dlg.ShowDialog() == true;
    }

    /// <summary>Returns the saved customer's ID, or null when cancelled.</summary>
    public static int? EditCustomer(Customer? customer)
    {
        var c = customer ?? new Customer();
        var name = Box(c.Name); var phone = Box(c.Phone); var address = Box(c.Address);
        int? savedId = null;

        var dlg = new FormDialog(customer == null ? "Register customer" : "Edit customer");
        dlg.AddField("Name", name); dlg.AddField("Phone", phone); dlg.AddField("Address", address);

        dlg.OnSave = () =>
        {
            c.Name = name.Text; c.Phone = phone.Text; c.Address = address.Text;
            if (c.CustomerId == 0) savedId = CustomerRepository.Add(c, Session.CurrentUser.UserId);
            else { CustomerRepository.Update(c, Session.CurrentUser.UserId); savedId = c.CustomerId; }
            return true;
        };
        return dlg.ShowDialog() == true ? savedId : null;
    }

    public static bool EditUser(User? user)
    {
        var u = user ?? new User();
        var username = Box(u.Username); username.IsEnabled = u.UserId == 0;
        var fullName = Box(u.FullName);
        var role = Combo(Roles.All, u.Role);
        var password = new PasswordBox();
        var active = new CheckBox { Content = "Active (can log in)", IsChecked = u.IsActive };

        var dlg = new FormDialog(user == null ? "Add user" : "Edit user");
        dlg.AddField("Username", username); dlg.AddField("Full name", fullName); dlg.AddField("Role", role);
        if (u.UserId == 0) dlg.AddField("Password", password);
        dlg.AddField("", active);

        dlg.OnSave = () =>
        {
            u.Username = username.Text; u.FullName = fullName.Text;
            u.Role = role.SelectedItem as string ?? Roles.Cashier; u.IsActive = active.IsChecked == true;
            if (string.IsNullOrWhiteSpace(u.FullName)) throw new ArgumentException("Full name is required.");
            if (u.UserId == Session.CurrentUser.UserId && (!u.IsActive || u.Role != Roles.Admin))
                throw new ArgumentException("You cannot deactivate yourself or remove your own Admin role.");

            if (u.UserId == 0) UserRepository.Add(u, password.Password);
            else UserRepository.Update(u);
            AuditLog.Write(Session.CurrentUser.UserId, "User Saved", $"{u.Username} ({u.Role}) active={u.IsActive}");
            return true;
        };
        return dlg.ShowDialog() == true;
    }

    /// <summary>Asks for an amount (and an optional note). Returns null when cancelled.</summary>
    public static (decimal Amount, string Note)? AskAmount(string title, string prompt, decimal min, decimal max,
                                                         decimal initial = 0, bool showNote = true)
    {
        var amount = Box(initial == 0 ? "" : initial.ToString("0.##"));
        var note = Box();
        decimal value = 0;

        var dlg = new FormDialog(title) { SaveText = "OK" };
        dlg.AddField(prompt, amount);
        if (showNote) dlg.AddField("Note", note);
        dlg.OnSave = () => { value = Ui.ReadDecimal(amount, "Amount", min, max); return true; };
        dlg.Loaded += (_, _) => { amount.Focus(); amount.SelectAll(); };

        return dlg.ShowDialog() == true ? (value, note.Text.Trim()) : null;
    }

    /// <summary>Change your own password, or (admin) reset another user's.</summary>
    public static void ChangePassword(User user, bool requireCurrent)
    {
        var current = new PasswordBox(); var newPass = new PasswordBox(); var confirm = new PasswordBox();

        var dlg = new FormDialog($"Password for {user.Username}");
        if (requireCurrent) dlg.AddField("Current password", current);
        dlg.AddField("New password", newPass);
        dlg.AddField("Confirm", confirm);

        dlg.OnSave = () =>
        {
            if (requireCurrent && UserRepository.Authenticate(Session.CurrentUser.Username, current.Password) is null)
                throw new ArgumentException("Current password is wrong.");
            if (newPass.Password != confirm.Password) throw new ArgumentException("New passwords do not match.");
            UserRepository.SetPassword(user.UserId, newPass.Password);
            AuditLog.Write(Session.CurrentUser.UserId, "Password Changed", $"user #{user.UserId}");
            Ui.Info("Password updated.");
            return true;
        };
        dlg.ShowDialog();
    }

    /// <summary>Asks for one line of text. Returns null when cancelled.</summary>
    public static string? AskText(string title, string prompt)
    {
        var text = Box();
        var dlg = new FormDialog(title) { SaveText = "OK" };
        dlg.AddField(prompt, text);
        dlg.OnSave = () => text.Text.Trim().Length > 0 ? true : throw new ArgumentException("Please enter a value.");
        dlg.Loaded += (_, _) => text.Focus();
        return dlg.ShowDialog() == true ? text.Text.Trim() : null;
    }
}
