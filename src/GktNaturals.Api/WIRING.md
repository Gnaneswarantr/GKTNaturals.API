# Wiring Diagram — GktNaturals.Api

Shows how the three layers (Controller, BAL, DAL) connect through dependency injection, as registered in `Program.cs`.

## Layer flow

```
HTTP request
  -> Controller (HTTP, routing, auth)
  -> BAL (business logic)
  -> Repository (DAL, Dapper)
  -> IDbConnectionFactory -> SQL Server
```

## Dependency injection wiring

### Singletons (app-wide)

- `JwtOptions`
- `TokenService` (uses `JwtOptions`)
- `PaymentOptions`
- `IDbConnectionFactory` -> `SqlConnectionFactory` (uses connection string)

### Scoped repositories (DAL)

- `IUserRepository` -> `UserRepository`
- `ICatalogRepository` -> `CatalogRepository`
- `ICartRepository` -> `CartRepository`
- `IOrderRepository` -> `OrderRepository`
- `IInventoryRepository` -> `InventoryRepository`
- `ISettingsRepository` -> `SettingsRepository`
- `IReportRepository` -> `ReportRepository`

### Scoped BAL (business logic)

- `SettingsBal(ISettingsRepository)`
- `PricingBal(ICartRepository, ICatalogRepository, SettingsBal)`
- `CartBal(ICartRepository, ICatalogRepository, PricingBal)`
- `AuthBal(IUserRepository, TokenService, JwtOptions, CartBal)`
- `AccountBal(IUserRepository, IOrderRepository, ICatalogRepository)`
- `CatalogBal(ICatalogRepository, SettingsBal)`
- `OrderBal(IOrderRepository, ICartRepository, IUserRepository, ICatalogRepository, SettingsBal, PricingBal, CartBal)`
- `PaymentBal(IOrderRepository, SettingsBal, PaymentOptions)`
- `AdminCatalogBal(ICatalogRepository, IInventoryRepository)`
- `AdminOfferBal(ICatalogRepository, ISettingsRepository)`
- `AdminInventoryBal(IInventoryRepository)`
- `AdminDeliveryBal(ICatalogRepository, IOrderRepository)`
- `AdminCustomerBal(IUserRepository, IOrderRepository, ISettingsRepository)`
- `AdminUserBal(IUserRepository, ISettingsRepository)`
- `AdminReportBal(IReportRepository)`
- `AdminSettingsBal(SettingsBal, ISettingsRepository)`

### Controller -> BAL wiring

Root controllers:

- `AuthController` -> `AuthBal`
- `CatalogController` -> `CatalogBal`
- `CartController` -> `CartBal`
- `OrdersController` -> `OrderBal`
- `PaymentsController` -> `PaymentBal`
- `AccountController` -> `AccountBal`

Admin controllers:

- `AdminCatalogController` -> `AdminCatalogBal`
- `AdminCustomersController` -> `AdminCustomerBal`
- `AdminContentController` -> `AdminOfferBal`
- `AdminDeliveryController` -> `AdminDeliveryBal`
- `AdminInventoryController` -> `AdminInventoryBal`
- `AdminDashboardController` -> `AdminReportBal`
- `AdminOrdersController` -> `OrderBal`
- `AdminReportsController` -> `AdminReportBal`, `OrderBal`
- `AdminSettingsController` -> `AdminSettingsBal`
- `AdminUsersController` -> `AdminUserBal`
- `AdminOffersController` -> `AdminOfferBal`

### Cross-cutting

- `ApiExceptionMiddleware` (error handling)
- JWT bearer authentication + authorization policies
- CORS policy `storefront`
- Rate limiters: `auth` (20/min per IP), `public-write` (30/5min per IP)
- OpenAPI (development only)
- `DatabaseInitializer` (schema + seed on startup when `Database:AutoInitialize` is true)

## Mermaid view

```mermaid
flowchart TD
  subgraph Controllers
    AC[AuthController]
    CC[CatalogController]
    CaC[CartController]
    OC[OrdersController]
    PC[PaymentsController]
    AccC[AccountController]
    Adm[Admin controllers x11]
  end

  subgraph BAL
    AuthBal
    CatalogBal
    CartBal
    OrderBal
    PaymentBal
    AccountBal
    SettingsBal
    PricingBal
    AdminBals[Admin*Bal x9]
  end

  subgraph DAL
    UR[IUserRepository]
    CR[ICatalogRepository]
    CaR[ICartRepository]
    OR[IOrderRepository]
    IR[IInventoryRepository]
    SR[ISettingsRepository]
    RR[IReportRepository]
    CF[IDbConnectionFactory]
  end

  AC --> AuthBal
  CC --> CatalogBal
  CaC --> CartBal
  OC --> OrderBal
  PC --> PaymentBal
  AccC --> AccountBal
  Adm --> AdminBals
  Adm --> OrderBal

  AuthBal --> UR
  AuthBal --> CartBal
  AccountBal --> UR
  AccountBal --> OR
  AccountBal --> CR
  CatalogBal --> CR
  CatalogBal --> SettingsBal
  CartBal --> CaR
  CartBal --> CR
  CartBal --> PricingBal
  OrderBal --> OR
  OrderBal --> CaR
  OrderBal --> UR
  OrderBal --> CR
  OrderBal --> SettingsBal
  OrderBal --> PricingBal
  OrderBal --> CartBal
  PaymentBal --> OR
  PaymentBal --> SettingsBal
  PricingBal --> CaR
  PricingBal --> CR
  PricingBal --> SettingsBal
  SettingsBal --> SR
  AdminBals --> CR
  AdminBals --> IR
  AdminBals --> UR
  AdminBals --> OR
  AdminBals --> SR
  AdminBals --> SettingsBal

  UR --> CF
  CR --> CF
  CaR --> CF
  OR --> CF
  IR --> CF
  SR --> CF
  RR --> CF
  CF --> DB[(SQL Server)]
```
