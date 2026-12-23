using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GarmentPOS.App.Dialogs;
using GarmentPOS.App.Helpers;
using GarmentPOS.Core.Data;
using GarmentPOS.Core.Models;

namespace GarmentPOS.App.Pages;

/// <summary>Multi-category stock grid with name / gender / size filters.</summary>
public partial class InventoryPage : UserControl, IPage
{
    /// <summary>One category chip at the top (shown with a DataTemplate in the XAML).</summary>
    public record CategoryChip(int Id, string Name, int Count, bool IsSelected);

    private List<Product> _all = new();
    private int _categoryId;   // 0 = all categories
    private bool _loading = true;
    private readonly bool _canEdit = Session.CurrentUser.CanManage;

    public InventoryPage()
    {
        InitializeComponent();
        GenderCombo.ItemsSource = new[] { "All genders" }.Concat(Genders.All).ToList();
        GenderCombo.SelectedIndex = 0;

        if (!_canEdit)
        {
            ActionBar.Visibility = Visibility.Collapsed;
            ViewOnlyText.Visibility = Visibility.Visible;
            CostColumn.Visibility = Visibility.Collapsed;
        }
        _loading = false;
    }

    public void RefreshData()
    {
        _loading = true;
        _all = ProductRepository.GetAllActive();
        BuildCategoryChips();

        var keep = SizeCombo.SelectedItem as string;
        var sizes = new List<string> { "All sizes" };
        sizes.AddRange(ProductRepository.GetSizes());
        SizeCombo.ItemsSource = sizes;
        SizeCombo.SelectedItem = sizes.Contains(keep ?? "") ? keep : sizes[0];
        _loading = false;
        ApplyFilter();
    }

    /// <summary>LINQ: count the products of every category for the chips.</summary>
    private void BuildCategoryChips()
    {
        var chips = new List<CategoryChip> { new(0, "All", _all.Count, _categoryId == 0) };
        chips.AddRange(ProductRepository.GetCategories()
            .Select(c => new CategoryChip(c.CategoryId, c.Name, _all.Count(p => p.CategoryId == c.CategoryId), c.CategoryId == _categoryId)));
        CategoryList.ItemsSource = chips;
    }

    private void Category_Click(object sender, RoutedEventArgs e)
    {
        _categoryId = (int)((FrameworkElement)sender).Tag;
        ApplyFilter();
    }

    private void Filter_Changed(object sender, RoutedEventArgs e) => ApplyFilter();

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Clear();
        GenderCombo.SelectedIndex = 0;
        SizeCombo.SelectedIndex = 0;
        LowOnlyCheck.IsChecked = false;
    }

    private void ApplyFilter()
    {
        if (_loading) return;
        var list = ProductRepository.Apply(_all, new ProductFilter
        {
            Text = SearchBox.Text,
            CategoryId = _categoryId == 0 ? null : _categoryId,
            Gender = GenderCombo.SelectedIndex > 0 ? (string)GenderCombo.SelectedItem : null,
            Size = SizeCombo.SelectedIndex > 0 ? (string)SizeCombo.SelectedItem : null,
            LowStockOnly = LowOnlyCheck.IsChecked == true,
        });
        ProductsGrid.ItemsSource = list;

        FooterText.Text = $"{list.Count} products  ·  {list.Sum(p => p.Quantity):N0} units  ·  " +
                          $"retail value {Session.Money(list.Sum(p => p.Quantity * p.SalePrice))}" +
                          (_canEdit ? $"  ·  cost value {Session.Money(list.Sum(p => p.Quantity * p.CostPrice))}" : "") +
                          $"  ·  {list.Count(p => p.IsLowStock)} low on stock (highlighted)";
    }

    private Product? Selected => ProductsGrid.SelectedItem as Product;

    private void Add_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        if (EditDialogs.EditProduct(null, _categoryId == 0 ? null : _categoryId)) RefreshData();
    });

    private void Edit_Click(object sender, RoutedEventArgs e) => Ui.Run(EditSelected);

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_canEdit) Ui.Run(EditSelected);
    }

    private void EditSelected()
    {
        if (Selected is not { } p) { Ui.Error("Select a product."); return; }
        if (EditDialogs.EditProduct(p)) RefreshData();
    }

    private void Receive_Click(object sender, RoutedEventArgs e) => Ui.Run(() => AdjustStock(true));
    private void WriteOff_Click(object sender, RoutedEventArgs e) => Ui.Run(() => AdjustStock(false));

    private void AdjustStock(bool receive)
    {
        if (Selected is not { } p) { Ui.Error("Select a product."); return; }
        var result = EditDialogs.AskAmount(receive ? "Receive stock" : "Write off stock",
            $"{(receive ? "Units received" : "Units to remove")}", 1, receive ? 100_000 : Math.Max(1, p.Quantity), 1, showNote: false);
        if (result is not { } r) return;
        if (r.Amount != Math.Floor(r.Amount)) throw new ArgumentException("Units must be a whole number.");

        ProductRepository.AddStock(p.ProductId, receive ? (int)r.Amount : -(int)r.Amount, Session.CurrentUser.UserId);
        RefreshData();
    }

    private void Remove_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        if (Selected is not { } p) { Ui.Error("Select a product."); return; }
        if (!Ui.Confirm($"Remove '{p.Name} {p.Size}' from inventory?\nOld invoices will keep their records.")) return;
        ProductRepository.Deactivate(p.ProductId, Session.CurrentUser.UserId);
        RefreshData();
    });

    private void AddCategory_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        if (EditDialogs.AskText("Add category", "Category name") is not { } name) return;
        ProductRepository.AddCategory(name);
        RefreshData();
    });
}
