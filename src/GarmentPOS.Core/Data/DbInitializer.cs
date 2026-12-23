using System.Reflection;
using System.Text.RegularExpressions;
using GarmentPOS.Core.Security;
using Microsoft.Data.SqlClient;

namespace GarmentPOS.Core.Data;

/// <summary>Creates the local database, its tables and starter data the first time the app runs.</summary>
public static class DbInitializer
{
    public static void EnsureCreated()
    {
        var builder = new SqlConnectionStringBuilder(Db.ConnectionString);
        var dbName = builder.InitialCatalog;
        if (string.IsNullOrWhiteSpace(dbName)) throw new InvalidOperationException("Connection string has no Database name.");

        // 1) create the database itself (connect to master)
        builder.InitialCatalog = "master";
        using (var master = new SqlConnection(builder.ConnectionString))
        {
            master.Open();
            var exists = Db.Scalar<int?>(master, null, "SELECT DB_ID(@n)", ("n", dbName)) != null;
            if (!exists)
                Db.Execute(master, null, $"CREATE DATABASE [{dbName.Replace("]", "]]")}]");
        }

        // 2) create tables (script is idempotent)
        using var conn = Db.Open();
        foreach (var batch in SchemaBatches())
            Db.Execute(conn, null, batch);

        // 3) seed
        Seed(conn);
    }

    private static IEnumerable<string> SchemaBatches()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("GarmentPOS.Schema.sql")
                           ?? throw new InvalidOperationException("Schema.sql resource missing.");
        using var reader = new StreamReader(stream);
        var script = reader.ReadToEnd();
        return Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)
                    .Select(b => b.Trim())
                    .Where(b => b.Length > 0 && !b.Split('\n').All(l => l.TrimStart().StartsWith("--") || l.Trim().Length == 0));
    }

    private static void Seed(SqlConnection c)
    {
        if (Db.Scalar<int>(c, null, "SELECT COUNT(*) FROM Users") == 0)
        {
            AddUser(c, "admin", "admin123", "System Administrator", "Admin");
            AddUser(c, "manager", "manager123", "Store Manager", "Manager");
            AddUser(c, "cashier", "cashier123", "Counter Cashier", "Cashier");
        }

        if (Db.Scalar<int>(c, null, "SELECT COUNT(*) FROM Categories") == 0)
        {
            foreach (var cat in new[] { "Unstitched Cloth", "Stitched Suits", "Shawls", "Stallers", "Two-Piece Suits" })
                Db.Execute(c, null, "INSERT INTO Categories(Name) VALUES(@n)", ("n", cat));
        }

        if (Db.Scalar<int>(c, null, "SELECT COUNT(*) FROM Customers WHERE IsWalkIn = 1") == 0)
            Db.Execute(c, null, "INSERT INTO Customers(Name, IsWalkIn) VALUES('Walk-in Customer', 1)");

        if (Db.Scalar<int>(c, null, "SELECT COUNT(*) FROM Settings") == 0)
        {
            Db.Execute(c, null, "INSERT INTO Settings([Key],[Value]) VALUES('ShopName','Garment House'),('ShopAddress','Main Bazaar'),('ShopPhone','0300-0000000'),('Theme','Dark'),('Currency','Rs.')");
        }

        if (Db.Scalar<int>(c, null, "SELECT COUNT(*) FROM Employees") == 0)
        {
            Db.Execute(c, null, @"INSERT INTO Employees(Name, Phone, CommissionRate) VALUES
                ('Ali Raza','0301-1111111',2.00),('Sana Khan','0302-2222222',2.50),('Usman Tariq','0303-3333333',1.50)");
        }

        if (Db.Scalar<int>(c, null, "SELECT COUNT(*) FROM Customers WHERE IsWalkIn = 0") == 0)
        {
            Db.Execute(c, null, @"INSERT INTO Customers(Name, Phone, Address) VALUES
                ('Ayesha Malik','0321-4444444','Gulberg'),('Bilal Ahmed','0322-5555555','Model Town')");
        }

        if (Db.Scalar<int>(c, null, "SELECT COUNT(*) FROM Products") == 0)
        {
            int Cat(string n) => Db.Scalar<int>(c, null, "SELECT CategoryId FROM Categories WHERE Name=@n", ("n", n));
            var p = new (string Code, string Name, string Cat, string Gender, string Size, string Color, decimal Cost, decimal Sale, int Qty)[]
            {
                ("UC-001","Lawn 3m Printed","Unstitched Cloth","Women","3 m","Blue",1800,2600,40),
                ("UC-002","Khaddar 4.5m","Unstitched Cloth","Men","4.5 m","Brown",2400,3400,25),
                ("UC-003","Wash & Wear 4m","Unstitched Cloth","Men","4 m","White",2100,3000,30),
                ("SS-001","Embroidered Kurta","Stitched Suits","Women","M","Maroon",3500,5200,12),
                ("SS-002","Embroidered Kurta","Stitched Suits","Women","L","Maroon",3500,5200,8),
                ("SS-003","Shalwar Kameez","Stitched Suits","Men","L","Grey",3000,4500,15),
                ("SS-004","Kids Kurta Set","Stitched Suits","Kids","S","Yellow",1500,2300,4),
                ("SH-001","Pashmina Shawl","Shawls","Women","Free","Beige",4000,6500,10),
                ("SH-002","Wool Shawl","Shawls","Men","Free","Black",2800,4200,6),
                ("ST-001","Chiffon Staller","Stallers","Women","Free","Pink",700,1200,35),
                ("ST-002","Cotton Staller","Stallers","Women","Free","White",500,900,3),
                ("TP-001","Linen Two-Piece","Two-Piece Suits","Women","M","Green",2600,3900,14),
                ("TP-002","Cambric Two-Piece","Two-Piece Suits","Women","S","Peach",2300,3500,9),
            };
            foreach (var x in p)
                Db.Execute(c, null, @"INSERT INTO Products(Code,Name,CategoryId,Gender,Size,Color,CostPrice,SalePrice,Quantity,ReorderLevel)
                                      VALUES(@code,@name,@cat,@g,@s,@col,@cost,@sale,@q,5)",
                    ("code", x.Code), ("name", x.Name), ("cat", Cat(x.Cat)), ("g", x.Gender), ("s", x.Size),
                    ("col", x.Color), ("cost", x.Cost), ("sale", x.Sale), ("q", x.Qty));
        }
    }

    private static void AddUser(SqlConnection c, string user, string pass, string name, string role)
    {
        var (hash, salt) = PasswordHasher.Hash(pass);
        Db.Execute(c, null, "INSERT INTO Users(Username,PasswordHash,Salt,FullName,Role) VALUES(@u,@h,@s,@f,@r)",
            ("u", user), ("h", hash), ("s", salt), ("f", name), ("r", role));
    }
}

public static class DbMaintenance
{
    /// <summary>Full backup of the local database to a .bak file (restore it with SQL Server Management Studio or RESTORE DATABASE).</summary>
    public static void Backup(string filePath)
    {
        var db = new SqlConnectionStringBuilder(Db.ConnectionString).InitialCatalog;
        Db.Execute($"BACKUP DATABASE [{db.Replace("]", "]]")}] TO DISK = @p WITH INIT, NAME = 'GarmentPOS backup'", ("p", filePath));
    }
}
