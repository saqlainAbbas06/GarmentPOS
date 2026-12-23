using System.Windows;
using System.Windows.Controls;
using GarmentPOS.App.Helpers;

namespace GarmentPOS.App.Dialogs;

/// <summary>
/// Reusable form window. Example:
///   var dlg = new FormDialog("Add employee");
///   dlg.AddField("Name", nameBox);
///   dlg.OnSave = () => { ...save...; return true; };
///   if (dlg.ShowDialog() == true) ...
/// </summary>
public partial class FormDialog : Window
{
    /// <summary>DELEGATE called when Save is clicked. Return true to close the window.</summary>
    public Func<bool> OnSave { get; set; } = () => true;

    public string SaveText { set => SaveButton.Content = value; }

    public FormDialog(string title)
    {
        InitializeComponent();
        Title = title;
        Heading.Text = title;
        Owner = Ui.ActiveWindow();
    }

    /// <summary>Adds one "label | input" row.</summary>
    public void AddField(string label, FrameworkElement input)
    {
        var row = Fields.RowDefinitions.Count;
        Fields.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var text = new TextBlock { Text = label, Style = (Style)FindResource("FieldLabel") };
        Grid.SetRow(text, row);
        Grid.SetRow(input, row);
        Grid.SetColumn(input, 1);
        Fields.Children.Add(text);
        Fields.Children.Add(input);
    }

    private void Save_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        if (OnSave()) DialogResult = true;
    });
}
