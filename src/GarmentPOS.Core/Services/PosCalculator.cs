using GarmentPOS.Core.Models;

namespace GarmentPOS.Core.Services;

/// <summary>Result of pricing a cart at checkout.</summary>
public record CheckoutTotals(
    decimal SubTotal,
    decimal Discount,
    decimal Total,
    decimal AmountPaid,
    decimal ChangeGiven,
    decimal CreditAmount,
    decimal Commission);

/// <summary>
/// Pure business rules for the POS (no database / UI), so they can be unit tested.
/// </summary>
public static class PosCalculator
{
    public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static decimal SubTotal(IEnumerable<CartItem> cart) => Round(cart.Sum(i => i.UnitPrice * i.Quantity));

    /// <summary>Converts a discount (either a fixed amount or a percent) into an amount, clamped to the subtotal.</summary>
    public static decimal DiscountAmount(decimal subTotal, decimal discountValue, bool isPercent)
    {
        if (discountValue < 0) throw new ArgumentException("Discount cannot be negative.");
        var amount = isPercent ? subTotal * discountValue / 100m : discountValue;
        if (isPercent && discountValue > 100) throw new ArgumentException("Discount percent cannot exceed 100%.");
        if (amount > subTotal) throw new ArgumentException("Discount cannot be greater than the subtotal.");
        return Round(amount);
    }

    public static decimal Commission(decimal total, decimal ratePercent)
    {
        if (ratePercent < 0 || ratePercent > 100) throw new ArgumentException("Commission rate must be between 0 and 100.");
        return Round(total * ratePercent / 100m);
    }

    /// <summary>
    /// Validates the cart and payment and works out change / credit.
    /// Cash: paid must cover total, change is returned.
    /// Card: always exactly the total.
    /// Credit: customer may pay part now; the remainder is added to the customer's loan.
    /// </summary>
    public static CheckoutTotals Checkout(
        IReadOnlyCollection<CartItem> cart,
        decimal discountValue,
        bool discountIsPercent,
        string paymentMethod,
        decimal amountTendered,
        decimal commissionRate,
        bool customerIsWalkIn)
    {
        if (cart.Count == 0) throw new InvalidOperationException("The cart is empty.");
        foreach (var item in cart)
        {
            if (item.Quantity <= 0) throw new InvalidOperationException($"Invalid quantity for {item.Name}.");
            if (item.Quantity > item.AvailableStock)
                throw new InvalidOperationException($"Only {item.AvailableStock} of '{item.Name}' in stock.");
        }

        var sub = SubTotal(cart);
        var discount = DiscountAmount(sub, discountValue, discountIsPercent);
        var total = Round(sub - discount);
        if (amountTendered < 0) throw new ArgumentException("Amount paid cannot be negative.");

        decimal paid, change = 0, credit = 0;
        switch (paymentMethod)
        {
            case PaymentMethods.Cash:
                if (amountTendered < total)
                    throw new InvalidOperationException($"Cash received ({amountTendered:N2}) is less than the total ({total:N2}).");
                paid = total;
                change = Round(amountTendered - total);
                break;
            case PaymentMethods.Card:
                paid = total;
                break;
            case PaymentMethods.Credit:
                if (customerIsWalkIn)
                    throw new InvalidOperationException("Credit (loan) sales need a registered customer, not a walk-in.");
                paid = Math.Min(amountTendered, total);
                credit = Round(total - paid);
                break;
            default:
                throw new ArgumentException($"Unknown payment method '{paymentMethod}'.");
        }

        return new CheckoutTotals(sub, discount, total, Round(paid), change, credit, Commission(total, commissionRate));
    }

    /// <summary>Refund for returning <paramref name="qty"/> units of a line, honouring the invoice-level discount proportionally.</summary>
    public static decimal RefundForLine(decimal unitPrice, int qty, decimal invoiceSubTotal, decimal invoiceTotal)
    {
        if (qty <= 0) return 0;
        var factor = invoiceSubTotal == 0 ? 1m : invoiceTotal / invoiceSubTotal;
        return Round(unitPrice * qty * factor);
    }

    /// <summary>A refund first clears the customer's outstanding loan; the rest is paid back in cash.</summary>
    public static (decimal CreditAdjusted, decimal CashRefund) SplitRefund(decimal refund, decimal customerBalance)
    {
        var credit = customerBalance > 0 ? Math.Min(refund, customerBalance) : 0;
        return (Round(credit), Round(refund - credit));
    }
}
