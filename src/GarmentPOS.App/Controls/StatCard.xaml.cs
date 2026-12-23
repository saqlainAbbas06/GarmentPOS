using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GarmentPOS.App.Controls;

/// <summary>
/// DEPENDENCY PROPERTY example (Lab 08).
/// Title, Value, Icon and StripBrush are dependency properties, so they can be set in XAML,
/// bound to data, and the card redraws itself automatically when a value changes.
/// Usage: &lt;c:StatCard Title="Invoices Today" Icon="🧾" Value="12"/&gt;
/// </summary>
public partial class StatCard : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(StatCard), new PropertyMetadata(""));

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(string), typeof(StatCard), new PropertyMetadata("-"));

    public static readonly DependencyProperty IconProperty =
        DependencyProperty.Register(nameof(Icon), typeof(string), typeof(StatCard), new PropertyMetadata(""));

    public static readonly DependencyProperty StripBrushProperty =
        DependencyProperty.Register(nameof(StripBrush), typeof(Brush), typeof(StatCard), new PropertyMetadata(Brushes.SlateBlue));

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Value { get => (string)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public string Icon { get => (string)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public Brush StripBrush { get => (Brush)GetValue(StripBrushProperty); set => SetValue(StripBrushProperty, value); }

    public StatCard() => InitializeComponent();
}
