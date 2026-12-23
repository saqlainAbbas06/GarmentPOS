using GarmentPOS.Core.Data;
using GarmentPOS.Core.Models;
using GarmentPOS.Core.Security;
using GarmentPOS.Core.Services;
using Xunit;

namespace GarmentPOS.Tests;

public class BillingTests
{
    private static List<CartItem> Cart() => new()
    {
        new CartItem { ProductId = 1, Name = "Lawn", UnitPrice = 2600, Quantity = 2, AvailableStock = 10 },
        new CartItem { ProductId = 2, Name = "Shawl", UnitPrice = 6500, Quantity = 1, AvailableStock = 3 },
    };

    [Fact]
    public void Subtotal_is_sum_of_lines() => Assert.Equal(11700m, PosCalculator.SubTotal(Cart()));

    [Fact]
    public void Cash_sale_returns_change()
    {
        var t = PosCalculator.Checkout(Cart(), 0, false, PaymentMethods.Cash, 12000, 0, true);
        Assert.Equal(11700m, t.Total);
        Assert.Equal(300m, t.ChangeGiven);
        Assert.Equal(0m, t.CreditAmount);
    }

    [Fact]
    public void Cash_less_than_total_is_rejected() =>
        Assert.Throws<InvalidOperationException>(() => PosCalculator.Checkout(Cart(), 0, false, PaymentMethods.Cash, 1000, 0, true));

    [Fact]
    public void Percent_discount_and_commission()
    {
        var t = PosCalculator.Checkout(Cart(), 10, true, PaymentMethods.Card, 0, 2.5m, true);
        Assert.Equal(1170m, t.Discount);
        Assert.Equal(10530m, t.Total);
        Assert.Equal(10530m, t.AmountPaid);
        Assert.Equal(263.25m, t.Commission);
    }

    [Fact]
    public void Discount_larger_than_subtotal_is_rejected() =>
        Assert.Throws<ArgumentException>(() => PosCalculator.DiscountAmount(100, 150, false));

    [Fact]
    public void Credit_sale_books_unpaid_part_as_loan()
    {
        var t = PosCalculator.Checkout(Cart(), 0, false, PaymentMethods.Credit, 5000, 0, customerIsWalkIn: false);
        Assert.Equal(5000m, t.AmountPaid);
        Assert.Equal(6700m, t.CreditAmount);
    }

    [Fact]
    public void Walk_in_cannot_buy_on_credit() =>
        Assert.Throws<InvalidOperationException>(() => PosCalculator.Checkout(Cart(), 0, false, PaymentMethods.Credit, 0, 0, customerIsWalkIn: true));

    [Fact]
    public void Cannot_sell_more_than_stock()
    {
        var cart = Cart();
        cart[1].Quantity = 5;
        Assert.Throws<InvalidOperationException>(() => PosCalculator.Checkout(cart, 0, false, PaymentMethods.Card, 0, 0, true));
    }

    [Fact]
    public void Empty_cart_is_rejected() =>
        Assert.Throws<InvalidOperationException>(() => PosCalculator.Checkout(new List<CartItem>(), 0, false, PaymentMethods.Cash, 0, 0, true));
}

public class ReturnTests
{
    [Fact]
    public void Refund_shares_invoice_discount_proportionally() =>
        // invoice 10,000 subtotal, 9,000 after discount: returning a 2,000 item refunds 1,800
        Assert.Equal(1800m, PosCalculator.RefundForLine(2000, 1, 10000, 9000));

    [Fact]
    public void Refund_first_clears_loan_then_cash()
    {
        var (credit, cash) = PosCalculator.SplitRefund(5000, customerBalance: 3000);
        Assert.Equal(3000m, credit);
        Assert.Equal(2000m, cash);
    }

    [Fact]
    public void Refund_without_loan_is_all_cash()
    {
        var (credit, cash) = PosCalculator.SplitRefund(5000, 0);
        Assert.Equal(0m, credit);
        Assert.Equal(5000m, cash);
    }
}

public class CashoutTests
{
    [Fact]
    public void Expected_cash_formula()
    {
        var s = new CashoutSummary { OpeningFloat = 1000, CashSales = 20000, LoanPayments = 3000, CashRefunds = 1500, CardSales = 9999 };
        Assert.Equal(22500m, s.ExpectedCash); // card money is not in the drawer
    }
}

public class InventoryFilterTests
{
    private static readonly List<Product> Stock = new()
    {
        new Product { ProductId = 1, Code = "UC-001", Name = "Lawn 3m", CategoryId = 1, Gender = "Women", Size = "3 m", Quantity = 40, ReorderLevel = 5 },
        new Product { ProductId = 2, Code = "SS-001", Name = "Kurta", CategoryId = 2, Gender = "Women", Size = "M", Quantity = 3, ReorderLevel = 5 },
        new Product { ProductId = 3, Code = "SS-003", Name = "Shalwar Kameez", CategoryId = 2, Gender = "Men", Size = "L", Quantity = 0, ReorderLevel = 5 },
    };

    [Fact]
    public void Filters_by_category_gender_and_size()
    {
        var r = ProductRepository.Apply(Stock, new ProductFilter { CategoryId = 2, Gender = "Women", Size = "m" });
        Assert.Single(r);
        Assert.Equal("SS-001", r[0].Code);
    }

    [Fact]
    public void Text_search_matches_name_or_code()
    {
        Assert.Single(ProductRepository.Apply(Stock, new ProductFilter { Text = "kameez" }));
        Assert.Single(ProductRepository.Apply(Stock, new ProductFilter { Text = "uc-0" }));
    }

    [Fact]
    public void Low_stock_and_in_stock_flags()
    {
        Assert.Equal(2, ProductRepository.Apply(Stock, new ProductFilter { LowStockOnly = true }).Count);
        Assert.Equal(2, ProductRepository.Apply(Stock, new ProductFilter { InStockOnly = true }).Count);
    }
}

public class SecurityTests
{
    [Fact]
    public void Password_hash_verifies_and_rejects_wrong_password()
    {
        var (hash, salt) = PasswordHasher.Hash("admin123");
        Assert.True(PasswordHasher.Verify("admin123", hash, salt));
        Assert.False(PasswordHasher.Verify("Admin123", hash, salt));
        Assert.DoesNotContain("admin123", hash);
    }
}
