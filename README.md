# Garment POS & Inventory Management System

Desktop point of sale (POS) and inventory application for garment retail.
**C# · .NET 8 · WPF (XAML) · SQL Server LocalDB (local, fully offline)**

Advanced Programming lab project.

---

## 1. How to run (Windows)

1. Install **Visual Studio 2022** (Community is free) with the **".NET desktop development"** workload.
   This workload also installs **SQL Server Express LocalDB**, the local database engine.
   *(Without Visual Studio: install the .NET 8 SDK and "SQL Server Express LocalDB" separately.)*
2. Open `GarmentPOS.sln`.
3. Right-click **GarmentPOS.App** and choose **Set as Startup Project**, then press **F5**.

On first start the app creates the `GarmentPOS` database in LocalDB, all its tables and some sample data.
After that, **no internet is needed**: every record is stored on the local machine.
*(The very first build downloads the NuGet packages once. Later builds and all use of the app work offline.)*

From the command line: `dotnet run --project src/GarmentPOS.App`

### Default logins

| Username | Password | Role |
|---|---|---|
| `admin` | `admin123` | Admin: everything, including users, settings and backup |
| `manager` | `manager123` | Manager: stock, employees, reports and returns |
| `cashier` | `cashier123` | Cashier: sales, customers, loan payments and cashout |

Change these passwords under **Settings → Change my password** (or **Users → Reset password**).

### Database connection

`src/GarmentPOS.App/appsettings.json`:
```json
{ "ConnectionString": "Server=(localdb)\\MSSQLLocalDB;Database=GarmentPOS;Integrated Security=True;TrustServerCertificate=True" }
```
To use a full SQL Server Express install instead, change the server to `.\\SQLEXPRESS`.

---

## 2. Features (mapped to the proposal)

| Proposal objective | Where it is in the app |
|---|---|
| **POS checkout engine**: search items, fill the cart, live gross totals | **POS Terminal** (F2). Live search, filters, type or scan a code, editable cart quantities, live subtotal, discount, total, change and commission. F9 completes the sale. |
| **Multi-category inventory** with gender, name and size filters | **Inventory**. One tab button per category (Unstitched Cloth, Stitched Suits, Shawls, Stallers, Two-Piece Suits, or your own), filters for name, code, colour, ID, gender and size, low-stock highlighting, receive stock and write off stock. |
| **Employee commission**: assign staff to sales, rates calculated automatically | Choose a salesperson in the POS. Commission = total × rate%. It is reduced automatically when items are returned. The **Employees** page shows this month's earnings. |
| **Customer accounts & loans** | Walk-in and registered customers. Sell on **Credit**: a partial payment is allowed and the rest goes on the customer's loan. Each customer has a ledger, can make loan payments, and old paper loans can be entered. |
| **Invoice logs & returns** | **Invoices & Returns**. Search by date, number, customer or phone. View and reprint receipts. Partial or full **returns**: stock goes back, the refund first clears any loan and the rest is paid in cash, and invoice status is updated. |
| **Cashout & reporting** | **Cashout**. Per-cashier shift summary showing cash, card, credit, loan payments, refunds, expected cash and counted cash, with the over/short amount. **Reports** has 11 reports: daily sales, by category, top products, commissions, by cashier, profit, low stock, inventory value, loans, returns and audit log. Every report exports to CSV/Excel. |
| **UI customization**: Light Mode toggle | Header button **☀ Light Mode / 🌙 Dark Mode** (also in Settings). The choice is saved in the database. |
| **Employee accountability / secure logs** | Role-based login with PBKDF2-hashed passwords. Every sale, return, stock change, payment, login and cashout is written to the **Audit Log**. |
| **ACID-safe stock and invoices** | A checkout or return runs as **one SQL transaction**. Stock can never go negative, and invoice, stock and loan records stay in step. |

Extras: printable 80 mm receipts (print preview, works with "Microsoft Print to PDF"), a one-click **database backup** (.bak) under Settings, and a barcode-ready "type/scan code + Enter" box in the POS.

### Course topics used in the WPF frontend
| Lab topic | Where |
|---|---|
| WPF common controls | All pages: DataGrid, ComboBox, DatePicker, TabControl, RadioButton, ItemsControl, ... |
| Styles & templates | `Themes/Styles.xaml` (rounded buttons, custom TextBox / ComboBox / DataGrid templates) |
| Dark / Light theme | `Themes/Colors.*.xaml` + `Ui.SetTheme()` (DynamicResource) |
| Data templates | Customer & salesperson dropdowns (POS), category chips (Inventory), cashout figures |
| Dependency property | `Controls/StatCard.xaml.cs` (Title, Value, Icon, StripBrush) |
| Attached property | `Helpers/Hint.cs` (placeholder text for TextBox: `h:Hint.Text="..."`) |
| LINQ | Product / customer filters, totals, report totals, return lines |
| Exception handling | `Ui.Run()` and the global handler in `App.xaml.cs` |
| Properties, indexers, delegates | `Session.Settings["ShopName"]` indexer, `Func<UserControl>` page factories, `Action<string>` navigation, `FormDialog.OnSave` |
| Multithreading | Dashboard loads with a `BackgroundWorker`, database backup runs on the `ThreadPool`, reports use `Task.Run` + `await` |

### Keyboard shortcuts
`F2` opens the POS · `F4` searches products · `Enter` adds the selected product · `F9` completes the sale

---

## 3. Project structure

```
GarmentPOS.sln
├─ src/GarmentPOS.Core/          Class library (business logic + data access, no UI)
│   ├─ Models/Models.cs           Entities: Product, Invoice, Customer, Employee, ...
│   ├─ Services/PosCalculator.cs  Pure billing rules: totals, discount, commission, credit, refunds
│   ├─ Security/PasswordHasher.cs PBKDF2 password hashing
│   └─ Data/
│       ├─ Schema.sql             Database schema (run automatically, idempotent)
│       ├─ DbInitializer.cs       Creates DB + seed data; backup
│       ├─ Db.cs                  ADO.NET helper (parameterised queries, transactions)
│       ├─ Repositories.cs        Users, Products (LINQ filters), Employees, Customers/Loans, Settings, Audit
│       ├─ SalesRepository.cs     Checkout, Invoices, Returns, Cashout
│       └─ ReportService.cs       Reports, dashboard stats, CSV export
├─ src/GarmentPOS.App/           WPF desktop app (frontend)
│   ├─ App.xaml(.cs)              Start-up: DB init → Login → Main window; global error handler
│   ├─ Themes/                    Colors.Dark.xaml, Colors.Light.xaml (theme colours), Styles.xaml (styles & templates)
│   ├─ Views/                     LoginWindow, MainWindow (sidebar navigation)
│   ├─ Pages/                     Dashboard, POS, Inventory, Customers, Invoices, Cashout, Employees, Reports, Users, Settings
│   ├─ Dialogs/                   FormDialog (reusable add/edit form), ReturnWindow, InvoiceViewWindow, EditDialogs
│   ├─ Controls/                  StatCard (custom control with dependency properties)
│   └─ Helpers/                   Session, Ui helpers, Hint (attached property), converters, receipt printer
└─ tests/GarmentPOS.Tests/       xUnit tests: billing, discounts, credit, commission, refunds, cashout, LINQ filters, hashing
```

Run tests: `dotnet test tests/GarmentPOS.Tests` (25 tests).

### Database tables
`Users`, `Categories`, `Products`, `Employees`, `Customers`, `Invoices`, `InvoiceItems`, `Returns`, `ReturnItems`,
`CustomerLedger` (loans: + credit given / − payments), `Cashouts`, `AuditLog`, `Settings`.

---

## 4. Known limitations / future work
- A local database serves one terminal (as stated in the proposal). Future work: a client-server or cloud database shared by several counters.
- Barcode scanners already work as keyboard input in the POS code box. Printing barcode labels is future work.
