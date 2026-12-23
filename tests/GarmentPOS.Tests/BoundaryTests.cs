using GarmentPOS.Core.Models;
using GarmentPOS.Core.Services;
using Xunit;

namespace GarmentPOS.Tests;

/// <summary>Boundary cases: values exactly on, or just past, the allowed limit.</summary>
public class BoundaryTests
{
    // One item: price 2,600, quantity 2, so the subtotal is 5,200
    private static List<CartItem> Cart(int quantity = 2, int stock = 10) => new()
    {
        new CartItem { ProductId = 1, Name = "Lawn", UnitPrice = 2600, Quantity = quantity, AvailableStock = stock },
    };

    private static CheckoutTotals CashSale(List<CartItem> cart, decimal cash) =>
        PosCalculator.Checkout(cart, 0, false, PaymentMethods.Cash, cash, 0, true);

    [Fact]
    public void Exact_cash_gives_zero_change() => Assert.Equal(0m, CashSale(Cart(), 5200).ChangeGiven);

    [Fact]
    public void Cash_short_by_one_paisa_is_rejected() =>
        Assert.Throws<InvalidOperationException>(() => CashSale(Cart(), 5199.99m));

    [Fact]
    public void Last_unit_in_stock_can_be_sold() =>
        Assert.Equal(7800m, CashSale(Cart(quantity: 3, stock: 3), 7800).Total);

    [Fact]
    public void One_unit_more_than_stock_is_rejected() =>
        Assert.Throws<InvalidOperationException>(() => CashSale(Cart(quantity: 4, stock: 3), 10400));

    [Fact]
    public void Zero_quantity_is_rejected() =>
        Assert.Throws<InvalidOperationException>(() => CashSale(Cart(quantity: 0), 0));

    [Fact]
    public void Discount_of_100_percent_makes_total_zero() =>
        Assert.Equal(5200m, PosCalculator.DiscountAmount(5200, 100, true));

    [Fact]
    public void Discount_above_100_percent_is_rejected() =>
        Assert.Throws<ArgumentException>(() => PosCalculator.DiscountAmount(5200, 101, true));

    [Fact]
    public void Negative_discount_is_rejected() =>
        Assert.Throws<ArgumentException>(() => PosCalculator.DiscountAmount(5200, -1, false));
}
