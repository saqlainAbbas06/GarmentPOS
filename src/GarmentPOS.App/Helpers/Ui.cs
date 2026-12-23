using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace GarmentPOS.App.Helpers;

/// <summary>Small helpers used by every screen: messages, error handling, number input and theme switching.</summary>
public static class Ui
{
    public static bool IsLight { get; private set; }

    /// <summary>The window the user is working in (used as owner for dialogs).</summary>
    public static Window? ActiveWindow() =>
        Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);

    // ---------- messages ----------
    public static void Info(string msg, string title = "Garment POS") =>
        MessageBox.Show(msg, title, MessageBoxButton.OK, MessageBoxImage.Information);

    public static void Error(string msg) =>
        MessageBox.Show(msg, "Garment POS", MessageBoxButton.OK, MessageBoxImage.Warning);

    public static bool Confirm(string msg) =>
        MessageBox.Show(msg, "Please confirm", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    /// <summary>
    /// EXCEPTION HANDLING (Lab 03): runs UI work and turns validation / database errors into friendly messages.
    /// The work is passed in as a DELEGATE (Action).
    /// </summary>
    public static void Run(Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or FormatException) { Error(ex.Message); }
        catch (Microsoft.Data.SqlClient.SqlException ex) { Error("Database error:\n" + ex.Message); }
        catch (Exception ex) { Error("Unexpected error:\n" + ex.Message); }
    }

    // ---------- number input (WPF has no NumericUpDown, so we read numbers from a TextBox) ----------
    public static decimal ReadDecimal(TextBox box, string field, decimal min = 0, decimal max = 100_000_000)
    {
        var text = box.Text.Trim();
        if (text.Length == 0) return min > 0 ? throw new ArgumentException($"{field} is required.") : 0;
        if (!decimal.TryParse(text, out var value)) throw new ArgumentException($"{field} must be a number.");
        if (value < min || value > max) throw new ArgumentException($"{field} must be between {min:N2} and {max:N2}.");
        return value;
    }

    public static int ReadInt(TextBox box, string field, int min = 0, int max = 1_000_000)
    {
        var text = box.Text.Trim();
        if (!int.TryParse(text, out var value)) throw new ArgumentException($"{field} must be a whole number.");
        if (value < min || value > max) throw new ArgumentException($"{field} must be between {min} and {max}.");
        return value;
    }

    /// <summary>Same as decimal.TryParse but returns 0 for empty / wrong text (used for live totals while typing).</summary>
    public static decimal TryDecimal(string text) => decimal.TryParse(text, out var v) ? v : 0;

    // ---------- theme ----------
    /// <summary>Swaps the colour dictionary (index 0 in App.xaml). Every DynamicResource updates by itself.</summary>
    public static void SetTheme(string name)
    {
        IsLight = name == "Light";
        var file = IsLight ? "Themes/Colors.Light.xaml" : "Themes/Colors.Dark.xaml";
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        dictionaries[0] = new ResourceDictionary { Source = new Uri(file, UriKind.Relative) };
    }

    /// <summary>
    /// For grids bound to a DataTable (reports): fixes column bindings for names with spaces
    /// and formats money columns as 0.00.
    /// </summary>
    public static void UseAutoColumns(DataGrid grid, params string[] hidden)
    {
        grid.AutoGenerateColumns = true;
        grid.AutoGeneratingColumn += (_, e) =>
        {
            if (hidden.Contains(e.PropertyName)) { e.Cancel = true; return; }
            if (e.Column is DataGridTextColumn col)
            {
                var binding = new Binding($"[{e.PropertyName}]");
                if (e.PropertyType == typeof(decimal)) binding.StringFormat = "N2";
                if (e.PropertyType == typeof(DateTime)) binding.StringFormat = "dd-MMM-yyyy HH:mm";
                col.Binding = binding;
            }
        };
    }
}
