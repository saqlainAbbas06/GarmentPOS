namespace GarmentPOS.Core.Models;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string Cashier = "Cashier";
    public static readonly string[] All = { Admin, Manager, Cashier };
}

public static class PaymentMethods
{
    public const string Cash = "Cash";
    public const string Card = "Card";
    public const string Credit = "Credit";
    public static readonly string[] All = { Cash, Card, Credit };
}

public static class InvoiceStatus
{
    public const string Completed = "Completed";
    public const string PartiallyReturned = "Partially Returned";
    public const string Returned = "Returned";
}

public static class Genders
{
    public static readonly string[] All = { "Women", "Men", "Kids", "Unisex" };
}

public class User
{
    public int UserId { get; set; }
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Role { get; set; } = Roles.Cashier;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }

    public bool IsAdmin => Role == Roles.Admin;
    public bool CanManage => Role is Roles.Admin or Roles.Manager;
}

public class Category
{
    public int CategoryId { get; set; }
    public string Name { get; set; } = "";
    public override string ToString() => Name;
}

public class Product
{
    public int ProductId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public string Gender { get; set; } = "Women";
    public string Size { get; set; } = "";
    public string Color { get; set; } = "";
    public decimal CostPrice { get; set; }
    public decimal SalePrice { get; set; }
    public int Quantity { get; set; }
    public int ReorderLevel { get; set; } = 5;
    public bool IsActive { get; set; } = true;

    public bool IsLowStock => Quantity <= ReorderLevel;
}

public class Employee
{
    public int EmployeeId { get; set; }
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    /// <summary>Commission percentage, e.g. 2.5 means 2.5% of the invoice total.</summary>
    public decimal CommissionRate { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime HiredOn { get; set; } = DateTime.Today;
    public override string ToString() => EmployeeId == 0 ? Name : $"{Name} ({CommissionRate:0.##}%)";
}

public class Customer
{
    public int CustomerId { get; set; }
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Address { get; set; } = "";
    public bool IsWalkIn { get; set; }
    public decimal Balance { get; set; }
    public DateTime CreatedAt { get; set; }
    public override string ToString() => IsWalkIn ? Name : $"{Name} - {Phone}";
}

public class LedgerEntry
{
    public int LedgerId { get; set; }
    public int CustomerId { get; set; }
    public DateTime EntryDate { get; set; }
    public int? InvoiceId { get; set; }
    public string EntryType { get; set; } = "";
    /// <summary>Positive = customer owes more, negative = customer paid / credited.</summary>
    public decimal Amount { get; set; }
    public string Note { get; set; } = "";
    public string UserName { get; set; } = "";
}

public class CartItem
{
    public int ProductId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Size { get; set; } = "";
    public decimal UnitPrice { get; set; }
    public decimal CostPrice { get; set; }
    public int Quantity { get; set; }
    public int AvailableStock { get; set; }
    public decimal LineTotal => Math.Round(UnitPrice * Quantity, 2);
}

public class Invoice
{
    public int InvoiceId { get; set; }
    public string InvoiceNo { get; set; } = "";
    public DateTime InvoiceDate { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public int? EmployeeId { get; set; }
    public string EmployeeName { get; set; } = "";
    public int UserId { get; set; }
    public string CashierName { get; set; } = "";
    public decimal SubTotal { get; set; }
    public decimal Discount { get; set; }
    public decimal Total { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal CreditAmount { get; set; }
    public decimal ChangeGiven { get; set; }
    public string PaymentMethod { get; set; } = PaymentMethods.Cash;
    public decimal CommissionRate { get; set; }
    public decimal Commission { get; set; }
    public decimal RefundedAmount { get; set; }
    public string Status { get; set; } = InvoiceStatus.Completed;
    public List<InvoiceItem> Items { get; set; } = new();
}

public class InvoiceItem
{
    public int InvoiceItemId { get; set; }
    public int InvoiceId { get; set; }
    public int ProductId { get; set; }
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string Size { get; set; } = "";
    public decimal UnitPrice { get; set; }
    public decimal CostPrice { get; set; }
    public int Quantity { get; set; }
    public int ReturnedQty { get; set; }
    public decimal LineTotal { get; set; }
    public int ReturnableQty => Quantity - ReturnedQty;
}

public class ReturnLine
{
    public int InvoiceItemId { get; set; }
    public int Quantity { get; set; }
}

public class ReturnRecord
{
    public int ReturnId { get; set; }
    public int InvoiceId { get; set; }
    public string InvoiceNo { get; set; } = "";
    public DateTime ReturnDate { get; set; }
    public decimal RefundAmount { get; set; }
    public decimal CashRefund { get; set; }
    public decimal CreditAdjusted { get; set; }
    public string Reason { get; set; } = "";
    public string UserName { get; set; } = "";
}

public class CashoutSummary
{
    public DateTime FromTime { get; set; }
    public DateTime ToTime { get; set; }
    public int InvoiceCount { get; set; }
    public decimal GrossSales { get; set; }
    public decimal Discounts { get; set; }
    public decimal CashSales { get; set; }
    public decimal CardSales { get; set; }
    public decimal CreditSales { get; set; }
    public decimal LoanPayments { get; set; }
    public decimal CashRefunds { get; set; }
    public decimal Commissions { get; set; }
    public decimal OpeningFloat { get; set; }
    public decimal ExpectedCash => OpeningFloat + CashSales + LoanPayments - CashRefunds;
}

public class Cashout
{
    public int CashoutId { get; set; }
    public DateTime CashoutDate { get; set; }
    public string UserName { get; set; } = "";
    public DateTime FromTime { get; set; }
    public DateTime ToTime { get; set; }
    public decimal GrossSales { get; set; }
    public decimal CashSales { get; set; }
    public decimal CardSales { get; set; }
    public decimal CreditSales { get; set; }
    public decimal LoanPayments { get; set; }
    public decimal CashRefunds { get; set; }
    public decimal Commissions { get; set; }
    public decimal OpeningFloat { get; set; }
    public decimal ExpectedCash { get; set; }
    public decimal CountedCash { get; set; }
    public decimal Difference { get; set; }
    public string Notes { get; set; } = "";
}

public class DashboardStats
{
    public decimal TodaySales { get; set; }
    public int TodayInvoices { get; set; }
    public int TodayItems { get; set; }
    public decimal MonthSales { get; set; }
    public int ProductCount { get; set; }
    public int StockUnits { get; set; }
    public int LowStockCount { get; set; }
    public decimal OutstandingLoans { get; set; }
}
