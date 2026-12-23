using System.Windows;

namespace GarmentPOS.App.Helpers;

/// <summary>
/// ATTACHED PROPERTY example (Lab 08).
/// WPF's TextBox has no "placeholder", so we attach one: &lt;TextBox h:Hint.Text="Search..." /&gt;.
/// The TextBox template in Themes/Styles.xaml shows this text in grey while the box is empty.
/// </summary>
public static class Hint
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.RegisterAttached("Text", typeof(string), typeof(Hint), new PropertyMetadata(""));

    public static string GetText(DependencyObject element) => (string)element.GetValue(TextProperty);
    public static void SetText(DependencyObject element, string value) => element.SetValue(TextProperty, value);
}
