using System.Data;
using System.Text;
using GarmentPOS.Core.Models;

namespace GarmentPOS.Core.Data;

/// <summary>Business reports; each returns a DataTable that the UI shows in a grid and can export to CSV.</summary>
public static class ReportService
{
    public static readonly string[] ReportNames =
    {
        "Sales Summary (by day)",
        "Sales by Category",
        "Top Selling Products",
        "Employee Commissions",
        "Sales by Cashier",
        "Profit Report",
        "Low Stock Items",
        "Inventory Valuation",
        "Customer Loans",
        "Returns & Refunds",
        "Audit Log",
    };

    public static DataTable Run(string name, DateTime from, DateTime to)
    {
        (string, object?)[] p = { ("f", from.Date), ("t", to.Date.AddDays(1)) };
        const string range = " i.InvoiceDate >= @f AND i.InvoiceDate < @t ";
        return name switch
        {
            "Sales Summary (by day)" => Db.Table($@"
                SELECT CAST(i.InvoiceDate AS DATE) AS [Date], COUNT(*) AS [Invoices], SUM(i.SubTotal) AS [Subtotal],
                       SUM(i.Discount) AS [Discounts], SUM(i.Total) AS [Gross Sales], SUM(i.RefundedAmount) AS [Refunds],
                       SUM(i.Total - i.RefundedAmount) AS [Net Sales], SUM(i.CreditAmount) AS [On Credit]
                FROM Invoices i WHERE {range} GROUP BY CAST(i.InvoiceDate AS DATE) ORDER BY [Date] DESC", p),

            "Sales by Category" => Db.Table($@"
                SELECT c.Name AS [Category], SUM(ii.Quantity - ii.ReturnedQty) AS [Units Sold],
                       SUM((ii.Quantity - ii.ReturnedQty) * ii.UnitPrice) AS [Sales Value]
                FROM InvoiceItems ii JOIN Invoices i ON i.InvoiceId = ii.InvoiceId
                JOIN Products pr ON pr.ProductId = ii.ProductId JOIN Categories c ON c.CategoryId = pr.CategoryId
                WHERE {range} GROUP BY c.Name ORDER BY [Sales Value] DESC", p),

            "Top Selling Products" => Db.Table($@"
                SELECT TOP 25 ii.ProductCode AS [Code], ii.ProductName AS [Product], ii.Size,
                       SUM(ii.Quantity - ii.ReturnedQty) AS [Units Sold], SUM((ii.Quantity - ii.ReturnedQty) * ii.UnitPrice) AS [Sales Value]
                FROM InvoiceItems ii JOIN Invoices i ON i.InvoiceId = ii.InvoiceId
                WHERE {range} GROUP BY ii.ProductCode, ii.ProductName, ii.Size ORDER BY [Units Sold] DESC", p),

            "Employee Commissions" => Db.Table($@"
                SELECT e.Name AS [Employee], e.CommissionRate AS [Rate %], COUNT(i.InvoiceId) AS [Invoices],
                       ISNULL(SUM(i.Total - i.RefundedAmount),0) AS [Net Sales], ISNULL(SUM(i.Commission),0) AS [Commission Earned]
                FROM Employees e LEFT JOIN Invoices i ON i.EmployeeId = e.EmployeeId AND {range}
                GROUP BY e.Name, e.CommissionRate ORDER BY [Commission Earned] DESC", p),

            "Sales by Cashier" => Db.Table($@"
                SELECT u.Username AS [Cashier], u.FullName AS [Name], COUNT(*) AS [Invoices], SUM(i.Total) AS [Gross Sales],
                       SUM(CASE WHEN i.PaymentMethod='Card' THEN i.AmountPaid ELSE 0 END) AS [Card],
                       SUM(CASE WHEN i.PaymentMethod<>'Card' THEN i.AmountPaid ELSE 0 END) AS [Cash],
                       SUM(i.CreditAmount) AS [On Credit]
                FROM Invoices i JOIN Users u ON u.UserId = i.UserId WHERE {range} GROUP BY u.Username, u.FullName", p),

            "Profit Report" => Db.Table($@"
                SELECT ii.ProductCode AS [Code], ii.ProductName AS [Product], SUM(ii.Quantity - ii.ReturnedQty) AS [Units],
                       SUM((ii.Quantity - ii.ReturnedQty) * ii.UnitPrice) AS [Revenue],
                       SUM((ii.Quantity - ii.ReturnedQty) * ii.CostPrice) AS [Cost],
                       SUM((ii.Quantity - ii.ReturnedQty) * (ii.UnitPrice - ii.CostPrice)) AS [Gross Profit]
                FROM InvoiceItems ii JOIN Invoices i ON i.InvoiceId = ii.InvoiceId
                WHERE {range} GROUP BY ii.ProductCode, ii.ProductName ORDER BY [Gross Profit] DESC", p),

            "Low Stock Items" => Db.Table(@"
                SELECT p.Code, p.Name AS [Product], c.Name AS [Category], p.Gender, p.Size, p.Quantity AS [In Stock], p.ReorderLevel AS [Reorder Level]
                FROM Products p JOIN Categories c ON c.CategoryId = p.CategoryId
                WHERE p.IsActive = 1 AND p.Quantity <= p.ReorderLevel ORDER BY p.Quantity"),

            "Inventory Valuation" => Db.Table(@"
                SELECT c.Name AS [Category], COUNT(p.ProductId) AS [Products], ISNULL(SUM(p.Quantity),0) AS [Units],
                       ISNULL(SUM(p.Quantity * p.CostPrice),0) AS [Cost Value], ISNULL(SUM(p.Quantity * p.SalePrice),0) AS [Retail Value]
                FROM Categories c LEFT JOIN Products p ON p.CategoryId = c.CategoryId AND p.IsActive = 1
                GROUP BY c.Name ORDER BY [Retail Value] DESC"),

            "Customer Loans" => Db.Table(@"
                SELECT cu.Name AS [Customer], cu.Phone, SUM(CASE WHEN l.Amount > 0 THEN l.Amount ELSE 0 END) AS [Total Credit Given],
                       -SUM(CASE WHEN l.Amount < 0 THEN l.Amount ELSE 0 END) AS [Total Repaid], SUM(l.Amount) AS [Outstanding],
                       MAX(l.EntryDate) AS [Last Activity]
                FROM CustomerLedger l JOIN Customers cu ON cu.CustomerId = l.CustomerId
                GROUP BY cu.Name, cu.Phone HAVING SUM(l.Amount) <> 0 ORDER BY [Outstanding] DESC"),

            "Returns & Refunds" => Db.Table(@"
                SELECT r.ReturnDate AS [Date], i.InvoiceNo AS [Invoice], u.Username AS [Processed By], r.RefundAmount AS [Refund],
                       r.CashRefund AS [Cash Paid Back], r.CreditAdjusted AS [Loan Reduced], r.Reason
                FROM Returns r JOIN Invoices i ON i.InvoiceId = r.InvoiceId JOIN Users u ON u.UserId = r.UserId
                WHERE r.ReturnDate >= @f AND r.ReturnDate < @t ORDER BY r.ReturnDate DESC", p),

            "Audit Log" => Db.Table(@"
                SELECT a.LogTime AS [Time], ISNULL(u.Username,'-') AS [User], a.Action, a.Details
                FROM AuditLog a LEFT JOIN Users u ON u.UserId = a.UserId
                WHERE a.LogTime >= @f AND a.LogTime < @t ORDER BY a.LogTime DESC", p),

            _ => throw new ArgumentException($"Unknown report '{name}'.")
        };
    }

    public static DashboardStats Dashboard()
    {
        using var c = Db.Open();
        var today = DateTime.Today;
        var month = new DateTime(today.Year, today.Month, 1);
        return new DashboardStats
        {
            TodaySales = Db.Scalar<decimal>(c, null, "SELECT ISNULL(SUM(Total - RefundedAmount),0) FROM Invoices WHERE InvoiceDate >= @d", ("d", today)),
            TodayInvoices = Db.Scalar<int>(c, null, "SELECT COUNT(*) FROM Invoices WHERE InvoiceDate >= @d", ("d", today)),
            TodayItems = Db.Scalar<int>(c, null, "SELECT ISNULL(SUM(ii.Quantity - ii.ReturnedQty),0) FROM InvoiceItems ii JOIN Invoices i ON i.InvoiceId=ii.InvoiceId WHERE i.InvoiceDate >= @d", ("d", today)),
            MonthSales = Db.Scalar<decimal>(c, null, "SELECT ISNULL(SUM(Total - RefundedAmount),0) FROM Invoices WHERE InvoiceDate >= @d", ("d", month)),
            ProductCount = Db.Scalar<int>(c, null, "SELECT COUNT(*) FROM Products WHERE IsActive=1"),
            StockUnits = Db.Scalar<int>(c, null, "SELECT ISNULL(SUM(Quantity),0) FROM Products WHERE IsActive=1"),
            LowStockCount = Db.Scalar<int>(c, null, "SELECT COUNT(*) FROM Products WHERE IsActive=1 AND Quantity <= ReorderLevel"),
            OutstandingLoans = Db.Scalar<decimal>(c, null, "SELECT ISNULL(SUM(Amount),0) FROM CustomerLedger"),
        };
    }

    public static DataTable RecentInvoices(int count = 15) => Db.Table($@"
        SELECT TOP {count} i.InvoiceNo AS [Invoice], i.InvoiceDate AS [Time], cu.Name AS [Customer], i.Total, i.PaymentMethod AS [Payment], i.Status
        FROM Invoices i JOIN Customers cu ON cu.CustomerId = i.CustomerId ORDER BY i.InvoiceDate DESC");

    /// <summary>Writes any DataTable to a CSV file (opens in Excel).</summary>
    public static void ExportCsv(DataTable table, string path)
    {
        static string Esc(object? v)
        {
            var s = v switch { DateTime d => d.ToString("yyyy-MM-dd HH:mm"), null => "", _ => v.ToString() ?? "" };
            return s.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", table.Columns.Cast<DataColumn>().Select(c => Esc(c.ColumnName))));
        foreach (DataRow row in table.Rows)
            sb.AppendLine(string.Join(",", row.ItemArray.Select(Esc)));
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }
}
