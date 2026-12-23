using GarmentPOS.Core.Models;
using GarmentPOS.Core.Security;
using Microsoft.Data.SqlClient;

namespace GarmentPOS.Core.Data;

public static class AuditLog
{
    public static void Write(int? userId, string action, string details) =>
        Db.Execute("INSERT INTO AuditLog(UserId,Action,Details) VALUES(@u,@a,@d)", ("u", userId), ("a", action), ("d", details));

    public static void Write(SqlConnection c, SqlTransaction tx, int? userId, string action, string details) =>
        Db.Execute(c, tx, "INSERT INTO AuditLog(UserId,Action,Details) VALUES(@u,@a,@d)", ("u", userId), ("a", action), ("d", details));
}

public static class SettingsRepository
{
    public static string Get(string key, string fallback = "") =>
        Db.Scalar<string>("SELECT [Value] FROM Settings WHERE [Key]=@k", ("k", key)) ?? fallback;

    public static void Set(string key, string value) =>
        Db.Execute(@"IF EXISTS(SELECT 1 FROM Settings WHERE [Key]=@k) UPDATE Settings SET [Value]=@v WHERE [Key]=@k
                     ELSE INSERT INTO Settings([Key],[Value]) VALUES(@k,@v)", ("k", key), ("v", value));
}

// ------------------------------------------------------------------ Users
public static class UserRepository
{
    private static User Map(SqlDataReader r) => new()
    {
        UserId = r.Int("UserId"), Username = r.Str("Username"), FullName = r.Str("FullName"),
        Role = r.Str("Role"), IsActive = r.Bool("IsActive"), CreatedAt = r.Date("CreatedAt")
    };

    public static User? Authenticate(string username, string password)
    {
        using var c = Db.Open();
        using var cmd = Db.Command(c, null, "SELECT * FROM Users WHERE Username=@u AND IsActive=1", ("u", username.Trim()));
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        if (!PasswordHasher.Verify(password, r.Str("PasswordHash"), r.Str("Salt"))) return null;
        return Map(r);
    }

    public static List<User> GetAll() => Db.Query("SELECT * FROM Users ORDER BY Username", Map);

    public static void Add(User u, string password)
    {
        if (string.IsNullOrWhiteSpace(u.Username)) throw new ArgumentException("Username is required.");
        if (password.Length < 4) throw new ArgumentException("Password must be at least 4 characters.");
        if (Db.Scalar<int>("SELECT COUNT(*) FROM Users WHERE Username=@u", ("u", u.Username.Trim())) > 0)
            throw new ArgumentException("That username already exists.");
        var (hash, salt) = PasswordHasher.Hash(password);
        Db.Execute("INSERT INTO Users(Username,PasswordHash,Salt,FullName,Role,IsActive) VALUES(@u,@h,@s,@f,@r,@a)",
            ("u", u.Username.Trim()), ("h", hash), ("s", salt), ("f", u.FullName), ("r", u.Role), ("a", u.IsActive));
    }

    public static void Update(User u) =>
        Db.Execute("UPDATE Users SET FullName=@f, Role=@r, IsActive=@a WHERE UserId=@id",
            ("f", u.FullName), ("r", u.Role), ("a", u.IsActive), ("id", u.UserId));

    public static void SetPassword(int userId, string password)
    {
        if (password.Length < 4) throw new ArgumentException("Password must be at least 4 characters.");
        var (hash, salt) = PasswordHasher.Hash(password);
        Db.Execute("UPDATE Users SET PasswordHash=@h, Salt=@s WHERE UserId=@id", ("h", hash), ("s", salt), ("id", userId));
    }
}

// ------------------------------------------------------------------ Products / inventory
public class ProductFilter
{
    public string Text { get; set; } = "";
    public int? CategoryId { get; set; }
    public string? Gender { get; set; }
    public string? Size { get; set; }
    public bool LowStockOnly { get; set; }
    public bool InStockOnly { get; set; }
}

public static class ProductRepository
{
    private const string Select = @"SELECT p.*, c.Name AS CategoryName FROM Products p JOIN Categories c ON c.CategoryId = p.CategoryId";

    private static Product Map(SqlDataReader r) => new()
    {
        ProductId = r.Int("ProductId"), Code = r.Str("Code"), Name = r.Str("Name"), CategoryId = r.Int("CategoryId"),
        CategoryName = r.Str("CategoryName"), Gender = r.Str("Gender"), Size = r.Str("Size"), Color = r.Str("Color"),
        CostPrice = r.Dec("CostPrice"), SalePrice = r.Dec("SalePrice"), Quantity = r.Int("Quantity"),
        ReorderLevel = r.Int("ReorderLevel"), IsActive = r.Bool("IsActive")
    };

    public static List<Category> GetCategories() =>
        Db.Query("SELECT * FROM Categories ORDER BY CategoryId", r => new Category { CategoryId = r.Int("CategoryId"), Name = r.Str("Name") });

    public static void AddCategory(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Category name is required.");
        Db.Execute("INSERT INTO Categories(Name) VALUES(@n)", ("n", name.Trim()));
    }

    public static List<Product> GetAllActive() => Db.Query(Select + " WHERE p.IsActive = 1 ORDER BY p.Code", Map);

    public static Product? GetByCode(string code) =>
        Db.Query(Select + " WHERE p.Code=@c AND p.IsActive=1", Map, ("c", code.Trim())).FirstOrDefault();

    /// <summary>Filters stock in memory with LINQ (by name / code, category, gender, size).</summary>
    public static List<Product> Search(ProductFilter f) => Apply(GetAllActive(), f);

    public static List<Product> Apply(IEnumerable<Product> source, ProductFilter f)
    {
        var text = f.Text.Trim();
        return source
            .Where(p => text.Length == 0
                        || p.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
                        || p.Code.Contains(text, StringComparison.OrdinalIgnoreCase)
                        || p.Color.Contains(text, StringComparison.OrdinalIgnoreCase)
                        || p.ProductId.ToString() == text)
            .Where(p => f.CategoryId is null || p.CategoryId == f.CategoryId)
            .Where(p => string.IsNullOrEmpty(f.Gender) || p.Gender == f.Gender)
            .Where(p => string.IsNullOrEmpty(f.Size) || p.Size.Equals(f.Size, StringComparison.OrdinalIgnoreCase))
            .Where(p => !f.LowStockOnly || p.IsLowStock)
            .Where(p => !f.InStockOnly || p.Quantity > 0)
            .OrderBy(p => p.CategoryName).ThenBy(p => p.Name).ThenBy(p => p.Size)
            .ToList();
    }

    public static List<string> GetSizes() =>
        Db.Query("SELECT DISTINCT Size FROM Products WHERE IsActive=1 AND Size<>'' ORDER BY Size", r => r.Str("Size"));

    private static void Validate(Product p)
    {
        if (string.IsNullOrWhiteSpace(p.Code)) throw new ArgumentException("Product code is required.");
        if (string.IsNullOrWhiteSpace(p.Name)) throw new ArgumentException("Product name is required.");
        if (p.SalePrice < 0 || p.CostPrice < 0) throw new ArgumentException("Prices cannot be negative.");
        if (p.Quantity < 0) throw new ArgumentException("Quantity cannot be negative.");
        if (Db.Scalar<int>("SELECT COUNT(*) FROM Products WHERE Code=@c AND ProductId<>@id", ("c", p.Code.Trim()), ("id", p.ProductId)) > 0)
            throw new ArgumentException($"Code '{p.Code}' is already used by another product.");
    }

    public static void Add(Product p, int userId)
    {
        Validate(p);
        var id = Db.Scalar<int>(@"INSERT INTO Products(Code,Name,CategoryId,Gender,Size,Color,CostPrice,SalePrice,Quantity,ReorderLevel)
                                  OUTPUT INSERTED.ProductId
                                  VALUES(@code,@name,@cat,@g,@s,@col,@cost,@sale,@q,@re)",
            ("code", p.Code.Trim()), ("name", p.Name.Trim()), ("cat", p.CategoryId), ("g", p.Gender), ("s", p.Size.Trim()),
            ("col", p.Color.Trim()), ("cost", p.CostPrice), ("sale", p.SalePrice), ("q", p.Quantity), ("re", p.ReorderLevel));
        AuditLog.Write(userId, "Product Added", $"#{id} {p.Code} {p.Name} qty {p.Quantity}");
    }

    public static void Update(Product p, int userId)
    {
        Validate(p);
        Db.Execute(@"UPDATE Products SET Code=@code,Name=@name,CategoryId=@cat,Gender=@g,Size=@s,Color=@col,
                     CostPrice=@cost,SalePrice=@sale,Quantity=@q,ReorderLevel=@re WHERE ProductId=@id",
            ("code", p.Code.Trim()), ("name", p.Name.Trim()), ("cat", p.CategoryId), ("g", p.Gender), ("s", p.Size.Trim()),
            ("col", p.Color.Trim()), ("cost", p.CostPrice), ("sale", p.SalePrice), ("q", p.Quantity), ("re", p.ReorderLevel), ("id", p.ProductId));
        AuditLog.Write(userId, "Product Updated", $"#{p.ProductId} {p.Code} price {p.SalePrice:N2} qty {p.Quantity}");
    }

    /// <summary>Soft delete so old invoices keep their references.</summary>
    public static void Deactivate(int productId, int userId)
    {
        Db.Execute("UPDATE Products SET IsActive=0 WHERE ProductId=@id", ("id", productId));
        AuditLog.Write(userId, "Product Removed", $"#{productId}");
    }

    public static void AddStock(int productId, int qty, int userId)
    {
        if (qty == 0) return;
        var rows = Db.Execute("UPDATE Products SET Quantity = Quantity + @q WHERE ProductId=@id AND Quantity + @q >= 0", ("q", qty), ("id", productId));
        if (rows == 0) throw new InvalidOperationException("Stock cannot go below zero.");
        AuditLog.Write(userId, "Stock Adjusted", $"#{productId} by {qty:+#;-#;0}");
    }
}

// ------------------------------------------------------------------ Employees
public static class EmployeeRepository
{
    private static Employee Map(SqlDataReader r) => new()
    {
        EmployeeId = r.Int("EmployeeId"), Name = r.Str("Name"), Phone = r.Str("Phone"),
        CommissionRate = r.Dec("CommissionRate"), IsActive = r.Bool("IsActive"), HiredOn = r.Date("HiredOn")
    };

    public static List<Employee> GetAll(bool activeOnly = false) =>
        Db.Query("SELECT * FROM Employees" + (activeOnly ? " WHERE IsActive=1" : "") + " ORDER BY Name", Map);

    private static void Validate(Employee e)
    {
        if (string.IsNullOrWhiteSpace(e.Name)) throw new ArgumentException("Employee name is required.");
        if (e.CommissionRate < 0 || e.CommissionRate > 100) throw new ArgumentException("Commission rate must be between 0 and 100.");
    }

    public static void Add(Employee e, int userId)
    {
        Validate(e);
        Db.Execute("INSERT INTO Employees(Name,Phone,CommissionRate,IsActive,HiredOn) VALUES(@n,@p,@r,@a,@h)",
            ("n", e.Name.Trim()), ("p", e.Phone.Trim()), ("r", e.CommissionRate), ("a", e.IsActive), ("h", e.HiredOn.Date));
        AuditLog.Write(userId, "Employee Added", e.Name);
    }

    public static void Update(Employee e, int userId)
    {
        Validate(e);
        Db.Execute("UPDATE Employees SET Name=@n,Phone=@p,CommissionRate=@r,IsActive=@a,HiredOn=@h WHERE EmployeeId=@id",
            ("n", e.Name.Trim()), ("p", e.Phone.Trim()), ("r", e.CommissionRate), ("a", e.IsActive), ("h", e.HiredOn.Date), ("id", e.EmployeeId));
        AuditLog.Write(userId, "Employee Updated", $"{e.Name} rate {e.CommissionRate}%");
    }
}

// ------------------------------------------------------------------ Customers & loans
public static class CustomerRepository
{
    private const string Select = @"SELECT c.*, ISNULL((SELECT SUM(Amount) FROM CustomerLedger l WHERE l.CustomerId=c.CustomerId),0) AS Balance FROM Customers c";

    private static Customer Map(SqlDataReader r) => new()
    {
        CustomerId = r.Int("CustomerId"), Name = r.Str("Name"), Phone = r.Str("Phone"), Address = r.Str("Address"),
        IsWalkIn = r.Bool("IsWalkIn"), Balance = r.Dec("Balance"), CreatedAt = r.Date("CreatedAt")
    };

    public static List<Customer> GetAll(bool includeWalkIn = true) =>
        Db.Query(Select + (includeWalkIn ? "" : " WHERE c.IsWalkIn=0") + " ORDER BY c.IsWalkIn DESC, c.Name", Map);

    public static Customer? Get(int id) => Db.Query(Select + " WHERE c.CustomerId=@id", Map, ("id", id)).FirstOrDefault();

    public static decimal GetBalance(SqlConnection c, SqlTransaction tx, int customerId) =>
        Db.Scalar<decimal>(c, tx, "SELECT ISNULL(SUM(Amount),0) FROM CustomerLedger WHERE CustomerId=@id", ("id", customerId));

    private static void Validate(Customer cu)
    {
        if (string.IsNullOrWhiteSpace(cu.Name)) throw new ArgumentException("Customer name is required.");
        if (string.IsNullOrWhiteSpace(cu.Phone)) throw new ArgumentException("Phone number is required for registered customers.");
    }

    public static int Add(Customer cu, int userId)
    {
        Validate(cu);
        var id = Db.Scalar<int>("INSERT INTO Customers(Name,Phone,Address) OUTPUT INSERTED.CustomerId VALUES(@n,@p,@a)",
            ("n", cu.Name.Trim()), ("p", cu.Phone.Trim()), ("a", cu.Address.Trim()));
        AuditLog.Write(userId, "Customer Added", $"#{id} {cu.Name}");
        return id;
    }

    public static void Update(Customer cu, int userId)
    {
        Validate(cu);
        Db.Execute("UPDATE Customers SET Name=@n,Phone=@p,Address=@a WHERE CustomerId=@id AND IsWalkIn=0",
            ("n", cu.Name.Trim()), ("p", cu.Phone.Trim()), ("a", cu.Address.Trim()), ("id", cu.CustomerId));
        AuditLog.Write(userId, "Customer Updated", $"#{cu.CustomerId} {cu.Name}");
    }

    public static List<LedgerEntry> GetLedger(int customerId) =>
        Db.Query(@"SELECT l.*, u.Username FROM CustomerLedger l JOIN Users u ON u.UserId=l.UserId
                   WHERE l.CustomerId=@id ORDER BY l.EntryDate, l.LedgerId",
            r => new LedgerEntry
            {
                LedgerId = r.Int("LedgerId"), CustomerId = r.Int("CustomerId"), EntryDate = r.Date("EntryDate"),
                InvoiceId = r.IntN("InvoiceId"), EntryType = r.Str("EntryType"), Amount = r.Dec("Amount"),
                Note = r.Str("Note"), UserName = r.Str("Username")
            }, ("id", customerId));

    /// <summary>Customer pays back part (or all) of their loan in cash.</summary>
    public static void RecordPayment(int customerId, decimal amount, string note, int userId)
    {
        if (amount <= 0) throw new ArgumentException("Payment amount must be greater than zero.");
        Db.InTransaction((c, tx) =>
        {
            var balance = GetBalance(c, tx, customerId);
            if (amount > balance) throw new InvalidOperationException($"Payment ({amount:N2}) is more than the outstanding balance ({balance:N2}).");
            Db.Execute(c, tx, "INSERT INTO CustomerLedger(CustomerId,EntryType,Amount,Note,UserId) VALUES(@c,'Payment',@a,@n,@u)",
                ("c", customerId), ("a", -amount), ("n", note), ("u", userId));
            AuditLog.Write(c, tx, userId, "Loan Payment", $"Customer #{customerId} paid {amount:N2}");
        });
    }

    /// <summary>Records a loan given outside of a sale (e.g. carried over from the old paper ledger).</summary>
    public static void AddOpeningBalance(int customerId, decimal amount, string note, int userId)
    {
        if (amount <= 0) throw new ArgumentException("Amount must be greater than zero.");
        Db.Execute("INSERT INTO CustomerLedger(CustomerId,EntryType,Amount,Note,UserId) VALUES(@c,'Opening Balance',@a,@n,@u)",
            ("c", customerId), ("a", amount), ("n", note), ("u", userId));
        AuditLog.Write(userId, "Loan Added", $"Customer #{customerId} +{amount:N2}");
    }
}
