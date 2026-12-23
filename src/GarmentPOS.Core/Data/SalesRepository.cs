using System.Data;
using GarmentPOS.Core.Models;
using GarmentPOS.Core.Services;
using Microsoft.Data.SqlClient;

namespace GarmentPOS.Core.Data;

// ------------------------------------------------------------------ Sales (checkout)
public static class SalesService
{
    /// <summary>
    /// Saves an invoice, its lines, deducts stock and books any loan — all in ONE transaction,
    /// so stock and invoices can never get out of sync.
    /// </summary>
    public static Invoice CompleteSale(IReadOnlyCollection<CartItem> cart, decimal discountValue, bool discountIsPercent,
        string paymentMethod, decimal amountTendered, Customer customer, Employee? employee, User cashier)
    {
        var rate = employee?.CommissionRate ?? 0;
        var t = PosCalculator.Checkout(cart, discountValue, discountIsPercent, paymentMethod, amountTendered, rate, customer.IsWalkIn);

        var invoiceId = Db.InTransaction((c, tx) =>
        {
            var id = Db.Scalar<int>(c, tx, @"INSERT INTO Invoices(CustomerId,EmployeeId,UserId,SubTotal,Discount,Total,AmountPaid,CreditAmount,
                                                ChangeGiven,PaymentMethod,CommissionRate,Commission,Status)
                                             OUTPUT INSERTED.InvoiceId
                                             VALUES(@cu,@em,@us,@sub,@dis,@tot,@paid,@cred,@chg,@pm,@rate,@com,'Completed')",
                ("cu", customer.CustomerId), ("em", employee?.EmployeeId), ("us", cashier.UserId), ("sub", t.SubTotal),
                ("dis", t.Discount), ("tot", t.Total), ("paid", t.AmountPaid), ("cred", t.CreditAmount), ("chg", t.ChangeGiven),
                ("pm", paymentMethod), ("rate", rate), ("com", t.Commission));

            Db.Execute(c, tx, "UPDATE Invoices SET InvoiceNo = @no WHERE InvoiceId=@id",
                ("no", $"INV-{DateTime.Now:yyMMdd}-{id:D5}"), ("id", id));

            foreach (var item in cart)
            {
                // Deduct stock only if enough is left (guards against two counters selling the last piece)
                var rows = Db.Execute(c, tx, "UPDATE Products SET Quantity = Quantity - @q WHERE ProductId=@p AND Quantity >= @q AND IsActive=1",
                    ("q", item.Quantity), ("p", item.ProductId));
                if (rows == 0)
                {
                    var left = Db.Scalar<int>(c, tx, "SELECT Quantity FROM Products WHERE ProductId=@p", ("p", item.ProductId));
                    throw new InvalidOperationException($"Not enough stock for '{item.Name}'. Only {left} left.");
                }

                Db.Execute(c, tx, @"INSERT INTO InvoiceItems(InvoiceId,ProductId,ProductCode,ProductName,Size,UnitPrice,CostPrice,Quantity,LineTotal)
                                   VALUES(@i,@p,@code,@name,@size,@price,@cost,@q,@line)",
                    ("i", id), ("p", item.ProductId), ("code", item.Code), ("name", item.Name), ("size", item.Size),
                    ("price", item.UnitPrice), ("cost", item.CostPrice), ("q", item.Quantity), ("line", item.LineTotal));
            }

            if (t.CreditAmount > 0)
                Db.Execute(c, tx, "INSERT INTO CustomerLedger(CustomerId,InvoiceId,EntryType,Amount,Note,UserId) VALUES(@c,@i,'Credit Sale',@a,@n,@u)",
                    ("c", customer.CustomerId), ("i", id), ("a", t.CreditAmount), ("n", "Unpaid part of sale"), ("u", cashier.UserId));

            AuditLog.Write(c, tx, cashier.UserId, "Sale", $"Invoice #{id} total {t.Total:N2} via {paymentMethod}");
            return id;
        });

        return InvoiceRepository.Get(invoiceId)!;
    }
}

// ------------------------------------------------------------------ Invoices
public static class InvoiceRepository
{
    private const string Select = @"SELECT i.*, cu.Name AS CustomerName, ISNULL(e.Name,'') AS EmployeeName, u.FullName AS CashierName
                                    FROM Invoices i
                                    JOIN Customers cu ON cu.CustomerId = i.CustomerId
                                    JOIN Users u ON u.UserId = i.UserId
                                    LEFT JOIN Employees e ON e.EmployeeId = i.EmployeeId";

    private static Invoice Map(SqlDataReader r) => new()
    {
        InvoiceId = r.Int("InvoiceId"), InvoiceNo = r.Str("InvoiceNo"), InvoiceDate = r.Date("InvoiceDate"),
        CustomerId = r.Int("CustomerId"), CustomerName = r.Str("CustomerName"), EmployeeId = r.IntN("EmployeeId"),
        EmployeeName = r.Str("EmployeeName"), UserId = r.Int("UserId"), CashierName = r.Str("CashierName"),
        SubTotal = r.Dec("SubTotal"), Discount = r.Dec("Discount"), Total = r.Dec("Total"), AmountPaid = r.Dec("AmountPaid"),
        CreditAmount = r.Dec("CreditAmount"), ChangeGiven = r.Dec("ChangeGiven"), PaymentMethod = r.Str("PaymentMethod"),
        CommissionRate = r.Dec("CommissionRate"), Commission = r.Dec("Commission"), RefundedAmount = r.Dec("RefundedAmount"),
        Status = r.Str("Status")
    };

    private static InvoiceItem MapItem(SqlDataReader r) => new()
    {
        InvoiceItemId = r.Int("InvoiceItemId"), InvoiceId = r.Int("InvoiceId"), ProductId = r.Int("ProductId"),
        ProductCode = r.Str("ProductCode"), ProductName = r.Str("ProductName"), Size = r.Str("Size"),
        UnitPrice = r.Dec("UnitPrice"), CostPrice = r.Dec("CostPrice"), Quantity = r.Int("Quantity"),
        ReturnedQty = r.Int("ReturnedQty"), LineTotal = r.Dec("LineTotal")
    };

    public static List<Invoice> Search(DateTime from, DateTime to, string text)
    {
        text = text.Trim();
        return Db.Query(Select + @" WHERE i.InvoiceDate >= @f AND i.InvoiceDate < @t
                                    AND (@q = '' OR i.InvoiceNo LIKE '%' + @q + '%' OR cu.Name LIKE '%' + @q + '%' OR cu.Phone LIKE '%' + @q + '%')
                                    ORDER BY i.InvoiceDate DESC",
            Map, ("f", from.Date), ("t", to.Date.AddDays(1)), ("q", text));
    }

    public static Invoice? Get(int invoiceId)
    {
        var inv = Db.Query(Select + " WHERE i.InvoiceId=@id", Map, ("id", invoiceId)).FirstOrDefault();
        if (inv != null) inv.Items = GetItems(invoiceId);
        return inv;
    }

    public static Invoice? GetByNumber(string invoiceNo)
    {
        var id = Db.Scalar<int?>("SELECT InvoiceId FROM Invoices WHERE InvoiceNo=@n", ("n", invoiceNo.Trim()));
        return id is null ? null : Get(id.Value);
    }

    public static List<InvoiceItem> GetItems(int invoiceId) =>
        Db.Query("SELECT * FROM InvoiceItems WHERE InvoiceId=@id ORDER BY InvoiceItemId", MapItem, ("id", invoiceId));

    public static List<ReturnRecord> GetReturns(DateTime from, DateTime to) =>
        Db.Query(@"SELECT r.*, i.InvoiceNo, u.Username FROM Returns r JOIN Invoices i ON i.InvoiceId=r.InvoiceId JOIN Users u ON u.UserId=r.UserId
                   WHERE r.ReturnDate >= @f AND r.ReturnDate < @t ORDER BY r.ReturnDate DESC",
            r => new ReturnRecord
            {
                ReturnId = r.Int("ReturnId"), InvoiceId = r.Int("InvoiceId"), InvoiceNo = r.Str("InvoiceNo"),
                ReturnDate = r.Date("ReturnDate"), RefundAmount = r.Dec("RefundAmount"), CashRefund = r.Dec("CashRefund"),
                CreditAdjusted = r.Dec("CreditAdjusted"), Reason = r.Str("Reason"), UserName = r.Str("Username")
            }, ("f", from.Date), ("t", to.Date.AddDays(1)));
}

// ------------------------------------------------------------------ Returns & refunds
public static class ReturnService
{
    /// <summary>
    /// Returns items from an invoice: puts them back in stock, reduces the commission, and refunds the customer
    /// (first by reducing any loan they owe, the rest in cash). One transaction.
    /// </summary>
    public static ReturnRecord ProcessReturn(int invoiceId, IReadOnlyCollection<ReturnLine> lines, string reason, User user)
    {
        var toReturn = lines.Where(l => l.Quantity > 0).ToList();
        if (toReturn.Count == 0) throw new InvalidOperationException("Choose at least one item and quantity to return.");

        return Db.InTransaction((c, tx) =>
        {
            var inv = Db.Query(c, tx, "SELECT InvoiceId, CustomerId, SubTotal, Total, CommissionRate FROM Invoices WITH (UPDLOCK) WHERE InvoiceId=@id",
                r => new { CustomerId = r.Int("CustomerId"), SubTotal = r.Dec("SubTotal"), Total = r.Dec("Total"), Rate = r.Dec("CommissionRate") },
                ("id", invoiceId)).FirstOrDefault() ?? throw new InvalidOperationException("Invoice not found.");

            var items = Db.Query(c, tx, "SELECT * FROM InvoiceItems WHERE InvoiceId=@id", r => new
            {
                Id = r.Int("InvoiceItemId"), ProductId = r.Int("ProductId"), Name = r.Str("ProductName"),
                Price = r.Dec("UnitPrice"), Qty = r.Int("Quantity"), Returned = r.Int("ReturnedQty")
            }, ("id", invoiceId)).ToDictionary(x => x.Id);

            decimal refund = 0;
            var computed = new List<(int ItemId, int ProductId, int Qty, decimal Amount)>();
            foreach (var l in toReturn)
            {
                if (!items.TryGetValue(l.InvoiceItemId, out var it)) throw new InvalidOperationException("Item does not belong to this invoice.");
                if (l.Quantity > it.Qty - it.Returned)
                    throw new InvalidOperationException($"Only {it.Qty - it.Returned} of '{it.Name}' can still be returned.");
                var amount = PosCalculator.RefundForLine(it.Price, l.Quantity, inv.SubTotal, inv.Total);
                refund += amount;
                computed.Add((it.Id, it.ProductId, l.Quantity, amount));
            }

            var isWalkIn = Db.Scalar<bool>(c, tx, "SELECT IsWalkIn FROM Customers WHERE CustomerId=@id", ("id", inv.CustomerId));
            var balance = isWalkIn ? 0 : CustomerRepository.GetBalance(c, tx, inv.CustomerId);
            var (creditAdj, cash) = PosCalculator.SplitRefund(refund, balance);

            var returnId = Db.Scalar<int>(c, tx, @"INSERT INTO Returns(InvoiceId,UserId,RefundAmount,CashRefund,CreditAdjusted,Reason)
                                                   OUTPUT INSERTED.ReturnId VALUES(@i,@u,@r,@cash,@cred,@why)",
                ("i", invoiceId), ("u", user.UserId), ("r", refund), ("cash", cash), ("cred", creditAdj), ("why", reason));

            foreach (var x in computed)
            {
                Db.Execute(c, tx, "INSERT INTO ReturnItems(ReturnId,InvoiceItemId,ProductId,Quantity,Amount) VALUES(@r,@ii,@p,@q,@a)",
                    ("r", returnId), ("ii", x.ItemId), ("p", x.ProductId), ("q", x.Qty), ("a", x.Amount));
                Db.Execute(c, tx, "UPDATE InvoiceItems SET ReturnedQty = ReturnedQty + @q WHERE InvoiceItemId=@id", ("q", x.Qty), ("id", x.ItemId));
                Db.Execute(c, tx, "UPDATE Products SET Quantity = Quantity + @q WHERE ProductId=@p", ("q", x.Qty), ("p", x.ProductId));
            }

            if (creditAdj > 0)
                Db.Execute(c, tx, "INSERT INTO CustomerLedger(CustomerId,InvoiceId,EntryType,Amount,Note,UserId) VALUES(@c,@i,'Return Adjustment',@a,@n,@u)",
                    ("c", inv.CustomerId), ("i", invoiceId), ("a", -creditAdj), ("n", "Refund applied to loan"), ("u", user.UserId));

            var commissionBack = PosCalculator.Commission(refund, inv.Rate);
            var remaining = Db.Scalar<int>(c, tx, "SELECT SUM(Quantity - ReturnedQty) FROM InvoiceItems WHERE InvoiceId=@id", ("id", invoiceId));
            Db.Execute(c, tx, @"UPDATE Invoices SET RefundedAmount = RefundedAmount + @r,
                                Commission = CASE WHEN Commission - @cb < 0 THEN 0 ELSE Commission - @cb END,
                                Status = @s WHERE InvoiceId=@id",
                ("r", refund), ("cb", commissionBack), ("s", remaining == 0 ? InvoiceStatus.Returned : InvoiceStatus.PartiallyReturned), ("id", invoiceId));

            AuditLog.Write(c, tx, user.UserId, "Return", $"Invoice #{invoiceId} refund {refund:N2} (cash {cash:N2}, loan {creditAdj:N2})");

            return new ReturnRecord
            {
                ReturnId = returnId, InvoiceId = invoiceId, ReturnDate = DateTime.Now, RefundAmount = refund,
                CashRefund = cash, CreditAdjusted = creditAdj, Reason = reason, UserName = user.Username
            };
        });
    }
}

// ------------------------------------------------------------------ Cashout (end of shift / day)
public static class CashoutService
{
    public static DateTime LastCashoutTime(int userId) =>
        Db.Scalar<DateTime?>("SELECT MAX(ToTime) FROM Cashouts WHERE UserId=@u", ("u", userId)) ?? DateTime.Today;

    public static CashoutSummary Summarize(int userId, DateTime from, DateTime to)
    {
        using var c = Db.Open();
        (string, object?)[] P() => new (string, object?)[] { ("u", userId), ("f", from), ("t", to) };
        const string inv = " FROM Invoices WHERE UserId=@u AND InvoiceDate > @f AND InvoiceDate <= @t";

        return new CashoutSummary
        {
            FromTime = from, ToTime = to,
            InvoiceCount = Db.Scalar<int>(c, null, "SELECT COUNT(*)" + inv, P()),
            GrossSales = Db.Scalar<decimal>(c, null, "SELECT ISNULL(SUM(Total),0)" + inv, P()),
            Discounts = Db.Scalar<decimal>(c, null, "SELECT ISNULL(SUM(Discount),0)" + inv, P()),
            CashSales = Db.Scalar<decimal>(c, null, "SELECT ISNULL(SUM(AmountPaid),0)" + inv + " AND PaymentMethod IN ('Cash','Credit')", P()),
            CardSales = Db.Scalar<decimal>(c, null, "SELECT ISNULL(SUM(AmountPaid),0)" + inv + " AND PaymentMethod='Card'", P()),
            CreditSales = Db.Scalar<decimal>(c, null, "SELECT ISNULL(SUM(CreditAmount),0)" + inv, P()),
            Commissions = Db.Scalar<decimal>(c, null, "SELECT ISNULL(SUM(Commission),0)" + inv, P()),
            LoanPayments = Db.Scalar<decimal>(c, null, "SELECT ISNULL(-SUM(Amount),0) FROM CustomerLedger WHERE EntryType='Payment' AND UserId=@u AND EntryDate > @f AND EntryDate <= @t", P()),
            CashRefunds = Db.Scalar<decimal>(c, null, "SELECT ISNULL(SUM(CashRefund),0) FROM Returns WHERE UserId=@u AND ReturnDate > @f AND ReturnDate <= @t", P()),
        };
    }

    public static void Save(CashoutSummary s, decimal countedCash, string notes, User user)
    {
        var diff = PosCalculator.Round(countedCash - s.ExpectedCash);
        Db.Execute(@"INSERT INTO Cashouts(UserId,FromTime,ToTime,GrossSales,CashSales,CardSales,CreditSales,LoanPayments,CashRefunds,
                                          Commissions,OpeningFloat,ExpectedCash,CountedCash,Difference,Notes)
                     VALUES(@u,@f,@t,@g,@cs,@cd,@cr,@lp,@rf,@cm,@of,@ex,@cc,@df,@n)",
            ("u", user.UserId), ("f", s.FromTime), ("t", s.ToTime), ("g", s.GrossSales), ("cs", s.CashSales), ("cd", s.CardSales),
            ("cr", s.CreditSales), ("lp", s.LoanPayments), ("rf", s.CashRefunds), ("cm", s.Commissions), ("of", s.OpeningFloat),
            ("ex", s.ExpectedCash), ("cc", countedCash), ("df", diff), ("n", notes));
        AuditLog.Write(user.UserId, "Cashout", $"Expected {s.ExpectedCash:N2}, counted {countedCash:N2}, diff {diff:N2}");
    }

    public static DataTable History(DateTime from, DateTime to, int? userId = null) => Db.Table(@"
        SELECT co.CashoutId AS [#], co.CashoutDate AS [Date], u.Username AS [Cashier], co.GrossSales AS [Gross Sales],
               co.CashSales AS [Cash Sales], co.CardSales AS [Card], co.CreditSales AS [On Credit], co.LoanPayments AS [Loan Payments],
               co.CashRefunds AS [Cash Refunds], co.OpeningFloat AS [Opening Float], co.ExpectedCash AS [Expected Cash],
               co.CountedCash AS [Counted], co.Difference AS [Over/Short], co.Notes
        FROM Cashouts co JOIN Users u ON u.UserId = co.UserId
        WHERE co.CashoutDate >= @f AND co.CashoutDate < @t AND (@u IS NULL OR co.UserId = @u) ORDER BY co.CashoutDate DESC",
        ("f", from.Date), ("t", to.Date.AddDays(1)), ("u", userId));
}
