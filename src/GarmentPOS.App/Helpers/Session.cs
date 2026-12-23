using GarmentPOS.Core.Data;
using GarmentPOS.Core.Models;

namespace GarmentPOS.App.Helpers;

/// <summary>Who is logged in, plus shop settings cached for the session.</summary>
public static class Session
{
    public static User CurrentUser { get; set; } = null!;
    public static ShopSettings Settings { get; } = new();

    public static string Currency => Settings["Currency"];
    public static string ShopName => Settings["ShopName"];

    public static void LoadSettings()
    {
        Settings.Reload();
        Ui.SetTheme(SettingsRepository.Get("Theme", "Dark"));
    }

    public static string Money(decimal v) => $"{Currency} {v:N2}";
}

/// <summary>
/// INDEXER example (Lab 03): read a shop setting with Session.Settings["ShopName"].
/// Values are loaded once from the database and kept in a dictionary.
/// </summary>
public class ShopSettings
{
    private readonly Dictionary<string, string> _values = new();

    // default values used when a setting is missing in the database
    private static readonly string[] Keys = { "ShopName", "ShopAddress", "ShopPhone", "Currency" };
    private static readonly string[] Defaults = { "Garment House", "", "", "Rs." };

    public string this[string key] => _values.TryGetValue(key, out var v) && v != "" ? v : DefaultFor(key);

    public void Reload()
    {
        _values.Clear();
        foreach (var key in Keys) _values[key] = SettingsRepository.Get(key);
    }

    private static string DefaultFor(string key)
    {
        var i = Array.IndexOf(Keys, key);
        return i >= 0 ? Defaults[i] : "";
    }
}
