# GKT Naturals — Storefront & Admin Portal

E-commerce platform for a cold-pressed oils and A2 ghee brand: an Angular storefront with a
permission-aware admin portal, backed by an ASP.NET Core 10 Web API on SQL Server 2022.

- **Storefront:** home, categories, search & filtering, product detail with pack-size variants,
  combos, cart, checkout, UPI/COD payment, order tracking, account dashboard, wishlist, reviews, contact.
- **Admin:** dashboard, categories, products & variants, inventory, orders & dispatch, customers,
  coupons & combos, delivery zones, banners, pages, review moderation, enquiries, reports, staff & roles, settings.

## Stack

| Layer | Choice |
| --- | --- |
| API | ASP.NET Core 10 (`net10.0`), Controller → BLL → DAL layering, Dapper + Microsoft.Data.SqlClient, JWT auth, rate limiting |
| Database | SQL Server 2022 (LocalDB for local development) |
| Web | Angular 22, standalone components, zoneless, signals, SCSS design system |

```
GktNaturals.sln
src/
  GktNaturals.Api/            ASP.NET Core Web API (Controller → BLL → DAL)
    Controllers/              public + Admin/ endpoints — HTTP only, no SQL, no rules
    BLL/                      business rules, pricing, checkout, mapping to DTOs
    DAL/                      Dapper repositories (all SQL lives here)
      Abstractions.cs         repository interfaces
      Models.cs               row/read models, projection DTOs
      Repositories/           User, Catalog, Cart, Order, Inventory, Settings, Report
    Domain/Entities.cs        persistence POCOs used by the DAL and BLL
    Contracts/Dtos.cs         request/response shapes for the HTTP contract
    Database/                 Schema.sql (idempotent), initializer, demo seeder
    Infrastructure/           JWT, permissions, exception middleware, hashing, invoices
  GktNaturals.Web/            Angular application
    src/app/core/             typed API client, auth, cart, guards, interceptor
    src/app/features/store/   storefront + customer account pages
    src/app/features/admin/   admin portal pages
    src/app/features/auth/    login / register
    public/images/            hero + product photography
```

## Prerequisites

- .NET SDK 10
- SQL Server 2022 (Developer/Express) **or** SQL Server LocalDB (installed with Visual Studio / SQL Server Express)
- Node.js 20+ and npm

## Run locally

```bash
# 1. API — creates the database, applies the schema and seeds demo data on first run (Development only)
cd src/GktNaturals.Api
dotnet run --urls http://localhost:5099

# 2. Web — proxies /api to the API
cd src/GktNaturals.Web
npm install
npm start            # http://localhost:4200
```

`appsettings.Development.json` points at `(localdb)\MSSQLLocalDB` and enables `Database:AutoInitialize`,
`Database:Seed` and the UPI simulator. `appsettings.json` (used outside Development) points at
`Server=localhost` for a full SQL Server 2022 instance and disables both, plus payment simulation.

### Schema and seed (no EF Core, no migrations)

The database is created and maintained by `Database/DatabaseInitializer`, which runs the embedded
`Database/Schema.sql` on startup. The script is written with `IF OBJECT_ID(...) IS NULL` guards, so
running it against an existing database only adds what is missing and never drops or rewrites data.
Demo rows from `Database/SeedData` are inserted only when the `Users` table is empty.

To prepare a new environment, set `Database:AutoInitialize` (and `Database:Seed` for demo data) to
`true` in that environment's configuration, or run `Database/Schema.sql` against the server yourself.
The script needs permission to `CREATE DATABASE` when the database does not exist yet.

### Connection strings

```jsonc
// SQL Server 2022 (default profile)
"Server=localhost;Database=GktNaturals;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True"

// SQL Server LocalDB (Development)
"Server=(localdb)\\MSSQLLocalDB;Database=GktNaturals;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True"
```

### Seed accounts

| Role | Login | Password |
| --- | --- | --- |
| Admin | `admin@gktnaturals.in` | `Admin@123` |
| Manager | `manager@gktnaturals.in` | `Manager@123` |
| Support | `support@gktnaturals.in` | `Support@123` |
| Customer | `priya@example.com` | `Customer@123` |
| Customer | `arun@example.com` | `Customer@123` |

Seed data also includes 4 categories, 4 products with two pack sizes each, one combo,
the `WELCOME10` coupon, delivery zones for Coimbatore/Chennai/Bengaluru/Hyderabad/Kochi/Trivandrum
PIN codes, policy pages, three demo orders, reviews and an enquiry.

## API surface (`/api`)

| Area | Endpoints |
| --- | --- |
| Auth | `POST auth/register`, `POST auth/login`, `POST auth/refresh`, `POST auth/logout`, `GET auth/me`, `PUT auth/profile`, `POST auth/change-password` |
| Catalog | `GET catalog/categories`, `GET catalog/categories/{slug}`, `GET catalog/products`, `GET catalog/products/{slug}`, `GET catalog/products/{id}/reviews`, `POST catalog/products/{id}/reviews`, `GET catalog/combos`, `GET catalog/banners`, `GET catalog/pages/{slug}`, `GET catalog/store`, `GET catalog/serviceability/{pincode}`, `POST catalog/contact` |
| Cart | `GET cart`, `POST cart/items`, `PUT cart/items/{itemId}`, `DELETE cart/items/{itemId}`, `POST cart/coupon` |
| Orders | `POST orders`, `GET orders`, `GET orders/{id}`, `POST orders/{id}/cancel`, `GET orders/{id}/invoice` |
| Payments | `POST payments/orders/{orderId}/upi`, `GET payments/orders/{orderId}`, `POST payments/webhook/upi`, `POST payments/upi/simulate` (Development only), `GET payments/options` |
| Account | `GET account/dashboard`, addresses CRUD, `GET/POST/DELETE account/wishlist` |
| Admin | `admin/dashboard`, `admin/categories`, `admin/products`, `admin/inventory`, `admin/inventory/history`, `admin/orders`, `admin/customers`, `admin/coupons`, `admin/combos`, `admin/delivery/zones`, `admin/delivery/dispatch`, `admin/banners`, `admin/pages`, `admin/reviews`, `admin/enquiries`, `admin/reports`, `admin/reports/export`, `admin/users`, `admin/roles`, `admin/permissions`, `admin/settings`, `admin/audit-logs` |

All admin endpoints require a JWT whose role carries the matching permission
(`catalog.manage`, `orders.manage`, `delivery.manage`, `reports.view`, `users.manage`, `settings.manage`, …).

## Business rules enforced server-side

- **Layering:** controllers only translate HTTP, `BLL/*Bll` holds the rules, `DAL/Repositories` holds
  every SQL statement; a domain rule violation throws `DomainException`, which the middleware renders
  as RFC 7807 `{ title, status, detail, instance, traceId }`.
- **Money** is `decimal(18,2)`; every total (line price, discount, GST, delivery, payable) is
  recomputed by `PricingBll`. Client-submitted prices are never trusted.
- **Stock** is validated and decremented inside the order transaction (`OrderRepository.CreateAsync`);
  a shortfall rolls the whole order back and returns 409-style `DomainException`; cancellations restock.
- **Checkout is idempotent** — a repeated submit with the same key returns the original order
  instead of charging twice.
- **Coupons** validate window, minimum order, per-customer usage and total usage inside the order
  transaction; `WELCOME10` is 10% off, min ₹599, capped at ₹150.
- **Delivery** fee and free-delivery threshold come from the PIN code's zone (falling back to store
  settings), and non-serviceable PIN codes are rejected at checkout.
- **COD** is limited to the configured maximum order value; **UPI** callbacks are verified with an
  HMAC-SHA256 signature over the raw body. The in-app "simulate payment" action exists only in
  Development (`Payments:Upi:AllowSimulation`).
- **Reviews** are held for moderation before appearing on product pages.
- **Money formatting, dates and GST** follow Indian conventions; the storefront is responsive from
  360 px to desktop.

## Design system

Deep green `#275B2E`, leaf `#6E9B45`, cream `#FFF9E9` with gold accents, defined once in
`src/GktNaturals.Web/src/styles.scss` and shared by the storefront and admin portal.

## Not included (next phase)

Supplier and batch/expiry tracking, OTP verification, a separate promotions table (sale prices,
coupons and combos cover current offers), and real UPI/provider integration — the payment gateway is a
sandbox with signature verification and a development-only simulator.
