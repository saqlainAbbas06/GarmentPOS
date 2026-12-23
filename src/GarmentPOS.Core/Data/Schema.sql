-- =============================================================
--  Garment POS & Inventory - local SQL Server (LocalDB) schema
--  Executed automatically on first start (idempotent).
--  Batches are separated by GO.
-- =============================================================

IF OBJECT_ID('dbo.Users') IS NULL
CREATE TABLE dbo.Users (
    UserId        INT IDENTITY(1,1) PRIMARY KEY,
    Username      NVARCHAR(50)  NOT NULL UNIQUE,
    PasswordHash  NVARCHAR(200) NOT NULL,
    Salt          NVARCHAR(100) NOT NULL,
    FullName      NVARCHAR(100) NOT NULL,
    Role          NVARCHAR(20)  NOT NULL CHECK (Role IN ('Admin','Manager','Cashier')),
    IsActive      BIT NOT NULL DEFAULT 1,
    CreatedAt     DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);
GO

IF OBJECT_ID('dbo.Categories') IS NULL
CREATE TABLE dbo.Categories (
    CategoryId  INT IDENTITY(1,1) PRIMARY KEY,
    Name        NVARCHAR(60) NOT NULL UNIQUE
);
GO

IF OBJECT_ID('dbo.Products') IS NULL
CREATE TABLE dbo.Products (
    ProductId     INT IDENTITY(1,1) PRIMARY KEY,
    Code          NVARCHAR(30)  NOT NULL UNIQUE,
    Name          NVARCHAR(120) NOT NULL,
    CategoryId    INT NOT NULL REFERENCES dbo.Categories(CategoryId),
    Gender        NVARCHAR(10)  NOT NULL,
    Size          NVARCHAR(20)  NOT NULL DEFAULT '',
    Color         NVARCHAR(30)  NOT NULL DEFAULT '',
    CostPrice     DECIMAL(12,2) NOT NULL CHECK (CostPrice >= 0),
    SalePrice     DECIMAL(12,2) NOT NULL CHECK (SalePrice >= 0),
    Quantity      INT NOT NULL DEFAULT 0 CHECK (Quantity >= 0),
    ReorderLevel  INT NOT NULL DEFAULT 5,
    IsActive      BIT NOT NULL DEFAULT 1,
    CreatedAt     DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);
GO

IF OBJECT_ID('dbo.Employees') IS NULL
CREATE TABLE dbo.Employees (
    EmployeeId      INT IDENTITY(1,1) PRIMARY KEY,
    Name            NVARCHAR(100) NOT NULL,
    Phone           NVARCHAR(30)  NOT NULL DEFAULT '',
    CommissionRate  DECIMAL(5,2)  NOT NULL DEFAULT 0 CHECK (CommissionRate BETWEEN 0 AND 100),
    IsActive        BIT NOT NULL DEFAULT 1,
    HiredOn         DATE NOT NULL DEFAULT CAST(GETDATE() AS DATE)
);
GO

IF OBJECT_ID('dbo.Customers') IS NULL
CREATE TABLE dbo.Customers (
    CustomerId  INT IDENTITY(1,1) PRIMARY KEY,
    Name        NVARCHAR(100) NOT NULL,
    Phone       NVARCHAR(30)  NOT NULL DEFAULT '',
    Address     NVARCHAR(200) NOT NULL DEFAULT '',
    IsWalkIn    BIT NOT NULL DEFAULT 0,
    CreatedAt   DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);
GO

IF OBJECT_ID('dbo.Invoices') IS NULL
CREATE TABLE dbo.Invoices (
    InvoiceId       INT IDENTITY(1,1) PRIMARY KEY,
    InvoiceNo       NVARCHAR(30) NOT NULL DEFAULT '',
    InvoiceDate     DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    CustomerId      INT NOT NULL REFERENCES dbo.Customers(CustomerId),
    EmployeeId      INT NULL REFERENCES dbo.Employees(EmployeeId),
    UserId          INT NOT NULL REFERENCES dbo.Users(UserId),
    SubTotal        DECIMAL(12,2) NOT NULL,
    Discount        DECIMAL(12,2) NOT NULL DEFAULT 0,
    Total           DECIMAL(12,2) NOT NULL,
    AmountPaid      DECIMAL(12,2) NOT NULL,
    CreditAmount    DECIMAL(12,2) NOT NULL DEFAULT 0,
    ChangeGiven     DECIMAL(12,2) NOT NULL DEFAULT 0,
    PaymentMethod   NVARCHAR(10)  NOT NULL CHECK (PaymentMethod IN ('Cash','Card','Credit')),
    CommissionRate  DECIMAL(5,2)  NOT NULL DEFAULT 0,
    Commission      DECIMAL(12,2) NOT NULL DEFAULT 0,
    RefundedAmount  DECIMAL(12,2) NOT NULL DEFAULT 0,
    Status          NVARCHAR(20)  NOT NULL DEFAULT 'Completed'
);
GO

IF OBJECT_ID('dbo.InvoiceItems') IS NULL
CREATE TABLE dbo.InvoiceItems (
    InvoiceItemId  INT IDENTITY(1,1) PRIMARY KEY,
    InvoiceId      INT NOT NULL REFERENCES dbo.Invoices(InvoiceId),
    ProductId      INT NOT NULL REFERENCES dbo.Products(ProductId),
    ProductCode    NVARCHAR(30)  NOT NULL,
    ProductName    NVARCHAR(120) NOT NULL,
    Size           NVARCHAR(20)  NOT NULL DEFAULT '',
    UnitPrice      DECIMAL(12,2) NOT NULL,
    CostPrice      DECIMAL(12,2) NOT NULL,
    Quantity       INT NOT NULL CHECK (Quantity > 0),
    ReturnedQty    INT NOT NULL DEFAULT 0,
    LineTotal      DECIMAL(12,2) NOT NULL
);
GO

IF OBJECT_ID('dbo.Returns') IS NULL
CREATE TABLE dbo.Returns (
    ReturnId        INT IDENTITY(1,1) PRIMARY KEY,
    InvoiceId       INT NOT NULL REFERENCES dbo.Invoices(InvoiceId),
    ReturnDate      DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    UserId          INT NOT NULL REFERENCES dbo.Users(UserId),
    RefundAmount    DECIMAL(12,2) NOT NULL,
    CashRefund      DECIMAL(12,2) NOT NULL,
    CreditAdjusted  DECIMAL(12,2) NOT NULL,
    Reason          NVARCHAR(200) NOT NULL DEFAULT ''
);
GO

IF OBJECT_ID('dbo.ReturnItems') IS NULL
CREATE TABLE dbo.ReturnItems (
    ReturnItemId   INT IDENTITY(1,1) PRIMARY KEY,
    ReturnId       INT NOT NULL REFERENCES dbo.Returns(ReturnId),
    InvoiceItemId  INT NOT NULL REFERENCES dbo.InvoiceItems(InvoiceItemId),
    ProductId      INT NOT NULL REFERENCES dbo.Products(ProductId),
    Quantity       INT NOT NULL,
    Amount         DECIMAL(12,2) NOT NULL
);
GO

IF OBJECT_ID('dbo.CustomerLedger') IS NULL
CREATE TABLE dbo.CustomerLedger (
    LedgerId    INT IDENTITY(1,1) PRIMARY KEY,
    CustomerId  INT NOT NULL REFERENCES dbo.Customers(CustomerId),
    EntryDate   DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    InvoiceId   INT NULL REFERENCES dbo.Invoices(InvoiceId),
    EntryType   NVARCHAR(30)  NOT NULL,   -- Credit Sale | Payment | Return Adjustment | Opening Balance
    Amount      DECIMAL(12,2) NOT NULL,   -- + increases what customer owes, - reduces it
    Note        NVARCHAR(200) NOT NULL DEFAULT '',
    UserId      INT NOT NULL REFERENCES dbo.Users(UserId)
);
GO

IF OBJECT_ID('dbo.Cashouts') IS NULL
CREATE TABLE dbo.Cashouts (
    CashoutId     INT IDENTITY(1,1) PRIMARY KEY,
    CashoutDate   DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    UserId        INT NOT NULL REFERENCES dbo.Users(UserId),
    FromTime      DATETIME2 NOT NULL,
    ToTime        DATETIME2 NOT NULL,
    GrossSales    DECIMAL(12,2) NOT NULL,
    CashSales     DECIMAL(12,2) NOT NULL,
    CardSales     DECIMAL(12,2) NOT NULL,
    CreditSales   DECIMAL(12,2) NOT NULL,
    LoanPayments  DECIMAL(12,2) NOT NULL,
    CashRefunds   DECIMAL(12,2) NOT NULL,
    Commissions   DECIMAL(12,2) NOT NULL,
    OpeningFloat  DECIMAL(12,2) NOT NULL,
    ExpectedCash  DECIMAL(12,2) NOT NULL,
    CountedCash   DECIMAL(12,2) NOT NULL,
    Difference    DECIMAL(12,2) NOT NULL,
    Notes         NVARCHAR(300) NOT NULL DEFAULT ''
);
GO

IF OBJECT_ID('dbo.AuditLog') IS NULL
CREATE TABLE dbo.AuditLog (
    LogId     INT IDENTITY(1,1) PRIMARY KEY,
    LogTime   DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    UserId    INT NULL REFERENCES dbo.Users(UserId),
    Action    NVARCHAR(50)  NOT NULL,
    Details   NVARCHAR(500) NOT NULL DEFAULT ''
);
GO

IF OBJECT_ID('dbo.Settings') IS NULL
CREATE TABLE dbo.Settings (
    [Key]    NVARCHAR(50)  PRIMARY KEY,
    [Value]  NVARCHAR(300) NOT NULL
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Invoices_Date')
    CREATE INDEX IX_Invoices_Date ON dbo.Invoices(InvoiceDate);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Ledger_Customer')
    CREATE INDEX IX_Ledger_Customer ON dbo.CustomerLedger(CustomerId);
GO
