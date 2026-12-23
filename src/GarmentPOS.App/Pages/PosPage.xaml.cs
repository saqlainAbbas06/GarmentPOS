using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using GarmentPOS.App.Dialogs;
using GarmentPOS.App.Helpers;
using GarmentPOS.Core.Data;
using GarmentPOS.Core.Models;
using GarmentPOS.Core.Services;

namespace GarmentPOS.App.Pages;

/// <summary>Point-of-sale terminal: search stock, build a cart, assign a salesperson, take payment.</summary>
public partial class PosPage : UserControl, IPage
{
    private List<Product> _allProducts = new();
    private readonly ObservableCollection<CartItem> _cart = new();
    private bool _loading = true;   // true while the page / combo boxes are being filled (ignore change events)

    public PosPage()
    {
        InitializeComponent();
        CartGrid.ItemsSource = _cart;
        PaymentCombo.ItemsSource = PaymentMethods.All;
        PaymentCombo.SelectedIndex = 0;
        GenderCombo.ItemsSource = new[] { "All genders" }.Concat(Genders.All).ToList();
        GenderCombo.SelectedIndex = 0;
        _loading = false;
    }

    public void RefreshData()
    {
        _loading = true;
        _allProducts = ProductRepository.GetAllActive();

        var keepCategory = (CategoryCombo.SelectedItem as Category)?.CategoryId ?? 0;
        var categories = new List<Category> { new() { CategoryId = 0, Name = "All categories" } };
        categories.AddRange(ProductRepository.GetCategories());
        CategoryCombo.ItemsSource = categories;
        CategoryCombo.SelectedItem = categories.FirstOrDefault(c => c.CategoryId == keepCategory) ?? categories[0];

        var keepSize = SizeCombo.SelectedItem as string;
        var sizes = new List<string> { "All sizes" };
        sizes.AddRange(ProductRepository.GetSizes());
        SizeCombo.ItemsSource = sizes;
        SizeCombo.SelectedItem = sizes.Contains(keepSize ?? "") ? keepSize : sizes[0];

        LoadPeople();
        _loading = false;
        ApplyFilter();
        ShowCustomerInfo();

        // refresh stock numbers for items already in the cart
        foreach (var item in _cart)
            item.AvailableStock = _allProducts.FirstOrDefault(p => p.ProductId == item.ProductId)?.Quantity ?? 0;
        Recalculate();
        SearchBox.Focus();
    }

    private void LoadPeople(int? selectCustomerId = null)
    {
        var keepCustomer = selectCustomerId ?? (CustomerCombo.SelectedItem as Customer)?.CustomerId;
        var customers = CustomerRepository.GetAll();
        CustomerCombo.ItemsSource = customers;
        CustomerCombo.SelectedItem = customers.FirstOrDefault(c => c.CustomerId == keepCustomer) ?? customers.FirstOrDefault();

        var keepEmployee = (EmployeeCombo.SelectedItem as Employee)?.EmployeeId;
        var employees = new List<Employee> { new() { EmployeeId = 0, Name = "— none —" } };
        employees.AddRange(EmployeeRepository.GetAll(activeOnly: true));
        EmployeeCombo.ItemsSource = employees;
        EmployeeCombo.SelectedItem = employees.FirstOrDefault(e => e.EmployeeId == keepEmployee) ?? employees[0];
    }

    // ---------------- product search (LINQ on the cached list, no database call while typing) ----------------

    private void Filter_Changed(object sender, RoutedEventArgs e) => ApplyFilter();

    private void ApplyFilter()
    {
        if (_loading) return;
        var filter = new ProductFilter
        {
            Text = SearchBox.Text,
            CategoryId = CategoryCombo.SelectedItem is Category { CategoryId: > 0 } c ? c.CategoryId : null,
            Gender = GenderCombo.SelectedIndex > 0 ? (string)GenderCombo.SelectedItem : null,
            Size = SizeCombo.SelectedIndex > 0 ? (string)SizeCombo.SelectedItem : null,
        };
        ProductsGrid.ItemsSource = ProductRepository.Apply(_allProducts, filter);
    }

    private void ClearFilters_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Clear();
        CategoryCombo.SelectedIndex = 0;
        GenderCombo.SelectedIndex = 0;
        SizeCombo.SelectedIndex = 0;
    }

    // ---------------- keyboard ----------------

    private void Page_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F9) { Ui.Run(Checkout); e.Handled = true; }
        if (e.Key == Key.F4) { SearchBox.Focus(); SearchBox.SelectAll(); e.Handled = true; }
    }

    private void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { Ui.Run(AddSelected); e.Handled = true; }
        if (e.Key == Key.Down) { ProductsGrid.Focus(); e.Handled = true; }
    }

    private void ProductsGrid_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { Ui.Run(AddSelected); e.Handled = true; }
    }

    private void CodeBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Ui.Run(AddByCode);
    }

    // ---------------- cart ----------------

    private void ProductsGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => Ui.Run(AddSelected);
    private void AddSelected_Click(object sender, RoutedEventArgs e) => Ui.Run(AddSelected);

    private void AddSelected()
    {
        if (ProductsGrid.SelectedItem is not Product p) { Ui.Error("Select a product first."); return; }
        AddToCart(p, Ui.ReadInt(AddQtyBox, "Qty", 1, 999));
    }

    private void AddByCode()
    {
        var code = CodeBox.Text.Trim();
        if (code.Length == 0) return;
        var p = _allProducts.FirstOrDefault(x => x.Code.Equals(code, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"No product with code '{code}'.");
        AddToCart(p, Ui.ReadInt(AddQtyBox, "Qty", 1, 999));
        CodeBox.Clear();
    }

    private void AddToCart(Product p, int qty)
    {
        var existing = _cart.FirstOrDefault(i => i.ProductId == p.ProductId);
        var already = existing?.Quantity ?? 0;
        if (p.Quantity <= already) { Ui.Error($"'{p.Name}' is out of stock (only {p.Quantity} available)."); return; }
        if (already + qty > p.Quantity)
        {
            qty = p.Quantity - already;
            Ui.Info($"Only {p.Quantity} of '{p.Name}' in stock. Added {qty}.");
        }

        if (existing != null) existing.Quantity += qty;
        else _cart.Add(new CartItem
        {
            ProductId = p.ProductId, Code = p.Code, Name = p.Name, Size = p.Size, UnitPrice = p.SalePrice,
            CostPrice = p.CostPrice, Quantity = qty, AvailableStock = p.Quantity
        });
        AddQtyBox.Text = "1";
        CartChanged();
    }

    private CartItem? SelectedCartItem => CartGrid.SelectedItem as CartItem;

    private void Plus_Click(object sender, RoutedEventArgs e) => ChangeQty(+1);
    private void Minus_Click(object sender, RoutedEventArgs e) => ChangeQty(-1);

    private void ChangeQty(int delta)
    {
        if (SelectedCartItem is not { } item) return;
        item.Quantity += delta;
        CartChanged();
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedCartItem is { } item) _cart.Remove(item);
        Recalculate();
    }

    private void ClearCart_Click(object sender, RoutedEventArgs e)
    {
        if (_cart.Count > 0 && Ui.Confirm("Remove all items from the cart?")) ClearSale();
    }

    // run after the edited Qty is saved into the CartItem
    private void CartGrid_CellEditEnding(object? sender, DataGridCellEditEndingEventArgs e) =>
        Dispatcher.InvokeAsync(CartChanged, DispatcherPriority.Background);

    /// <summary>Keeps quantities between 1 and the stock, then redraws the cart and the totals.</summary>
    private void CartChanged()
    {
        foreach (var item in _cart.ToList())
        {
            if (item.Quantity > item.AvailableStock)
            {
                Ui.Info($"Only {item.AvailableStock} of '{item.Name}' in stock.");
                item.Quantity = item.AvailableStock;
            }
            if (item.Quantity <= 0) _cart.Remove(item);
        }
        CartGrid.Items.Refresh();
        Recalculate();
    }

    // ---------------- customer & totals ----------------

    private void Customer_Changed(object sender, SelectionChangedEventArgs e)
    {
        ShowCustomerInfo();
        Recalculate();
    }

    private void ShowCustomerInfo()
    {
        CustomerInfo.Text = CustomerCombo.SelectedItem is Customer { IsWalkIn: false } c
            ? $"Owes {Session.Money(c.Balance)}"
            : "Walk-in (no credit)";
    }

    private void NewCustomer_Click(object sender, RoutedEventArgs e) => Ui.Run(() =>
    {
        var id = EditDialogs.EditCustomer(null);
        if (id != null) LoadPeople(id);
    });

    private void Payment_Changed(object sender, SelectionChangedEventArgs e)
    {
        ReceivedBox.IsEnabled = PaymentCombo.SelectedItem as string != PaymentMethods.Card;
        Recalculate();
    }

    private void Totals_Changed(object sender, RoutedEventArgs e) => Recalculate();

    /// <summary>Live totals as the cart / discount / payment changes.</summary>
    private void Recalculate()
    {
        if (_loading) return;
        StatusText.Text = "";

        var sub = PosCalculator.SubTotal(_cart);
        decimal discount = 0;
        try { discount = PosCalculator.DiscountAmount(sub, Ui.TryDecimal(DiscountBox.Text), PercentCheck.IsChecked == true); }
        catch (ArgumentException ex) { StatusText.Text = ex.Message; }

        var total = sub - discount;
        var received = Ui.TryDecimal(ReceivedBox.Text);
        var rate = (EmployeeCombo.SelectedItem as Employee)?.CommissionRate ?? 0;

        SubTotalText.Text = Session.Money(sub);
        DiscountText.Text = "- " + Session.Money(discount);
        TotalText.Text = Session.Money(total);
        CommissionText.Text = rate > 0 ? $"{Session.Money(PosCalculator.Commission(total, rate))}  ({rate:0.##}%)" : "-";

        switch (PaymentCombo.SelectedItem as string ?? PaymentMethods.Cash)
        {
            case PaymentMethods.Card:
                ChangeCaption.Text = "Charged to card";
                ChangeText.Text = Session.Money(total);
                break;
            case PaymentMethods.Credit:
                ChangeCaption.Text = "Added to loan";
                ChangeText.Text = Session.Money(Math.Max(0, total - received));
                if (CustomerCombo.SelectedItem is Customer { IsWalkIn: true }) StatusText.Text = "Select a registered customer for credit sales.";
                break;
            default:
                ChangeCaption.Text = "Change to give";
                ChangeText.Text = received >= total ? Session.Money(received - total) : "Not enough cash";
                break;
        }
    }

    // ---------------- checkout ----------------

    private void Checkout_Click(object sender, RoutedEventArgs e) => Ui.Run(Checkout);

    private void Checkout()
    {
        if (_cart.Count == 0) { Ui.Error("The cart is empty."); return; }
        if (CustomerCombo.SelectedItem is not Customer customer) { Ui.Error("Choose a customer."); return; }
        var employee = EmployeeCombo.SelectedItem is Employee { EmployeeId: > 0 } emp ? emp : null;
        var method = (string)PaymentCombo.SelectedItem;
        var discount = Ui.ReadDecimal(DiscountBox, "Discount", 0, 10_000_000);
        var received = method == PaymentMethods.Card ? 0 : Ui.ReadDecimal(ReceivedBox, "Amount received");

        var invoice = SalesService.CompleteSale(_cart.ToList(), discount, PercentCheck.IsChecked == true, method,
            received, customer, employee, Session.CurrentUser);

        var msg = $"Invoice {invoice.InvoiceNo} saved.\n\nTotal: {Session.Money(invoice.Total)}";
        if (invoice.ChangeGiven > 0) msg += $"\nChange to give: {Session.Money(invoice.ChangeGiven)}";
        if (invoice.CreditAmount > 0) msg += $"\nAdded to {invoice.CustomerName}'s loan: {Session.Money(invoice.CreditAmount)}";
        msg += "\n\nShow / print the receipt?";
        if (MessageBox.Show(msg, "Sale complete", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
            ReceiptPrinter.Show(invoice);

        ClearSale();
        RefreshData();
    }

    private void ClearSale()
    {
        _cart.Clear();
        DiscountBox.Text = "0";
        PercentCheck.IsChecked = false;
        ReceivedBox.Text = "0";
        PaymentCombo.SelectedIndex = 0;
        CustomerCombo.SelectedIndex = 0;
        EmployeeCombo.SelectedIndex = 0;
        Recalculate();
    }
}
