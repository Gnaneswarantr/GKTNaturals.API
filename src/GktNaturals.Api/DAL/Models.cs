namespace GktNaturals.Api.DAL.Models;

public record PagedRows<T>(IReadOnlyList<T> Items, int Total);

public record CategoryRow(
    int Id, string Name, string Slug, string? Description, string? ImageUrl,
    int DisplayOrder, bool IsActive, int ProductCount);

public record VariantRow(
    int Id, int ProductId, string Sku, string Size, decimal Volume, string Unit,
    decimal Mrp, decimal SalePrice, int StockQuantity, int ReservedQuantity, int AvailableStock,
    int ReorderLevel, bool IsActive);

public record ImageRow(int Id, int ProductId, string Url, string? AltText, int DisplayOrder, bool IsPrimary);

public record ProductCardRow(
    int Id, string Name, string Slug, string CategoryName, string CategorySlug, string? ImageUrl,
    decimal? Rating, int ReviewCount, bool IsFeatured);

public record ProductSearchRow(
    int Id, string Name, string Slug, string CategoryName, string CategorySlug, string? ImageUrl,
    decimal? Rating, int ReviewCount, bool IsFeatured, decimal? MinPrice, int Total);

public record ProductHeaderRow(
    int Id, string Name, string Slug, int CategoryId, string CategoryName, string CategorySlug,
    string ShortDescription, string Description, string? Ingredients, string? UsageStorage,
    bool IsActive, bool IsFeatured, DateTime CreatedAt, decimal? Rating, int ReviewCount);

public record AdminProductRow(
    int Id, string Name, string Slug, string CategoryName, string? ImageUrl, int VariantCount,
    decimal MinPrice, int TotalStock, bool IsActive, bool IsFeatured, int Total);

public record ComboRow(
    int Id, string Name, string Slug, string? Description, string? ImageUrl, decimal ComboPrice,
    DateTime? StartsAt, DateTime? EndsAt, bool IsActive);

public record ComboItemRow(
    int Id, int ComboId, int ProductVariantId, int Quantity,
    string ProductName, string Size, string Sku, decimal Price, int AvailableStock);

public record CartLineRow(
    int Id, int CartId, int? VariantId, int? ComboId, int Quantity,
    string? ProductName, string? Size, string? Sku, string? ImageUrl, decimal? UnitPrice,
    bool VariantActive, bool ProductActive, int AvailableStock,
    string? ComboName, decimal? ComboPrice, bool ComboActive);

public record ComboComponentRow(
    int ComboId, int VariantId, int Quantity, string ProductName, string Size, string Sku,
    decimal Price, int AvailableStock);

public record ReviewRow(
    int Id, int ProductId, string ProductName, string ProductSlug, string CustomerName,
    int Rating, string Comment, DateTime CreatedAt, int Status);

public record EnquiryRow(int Id, string Name, string Phone, string? Email, string Message, int Status, DateTime CreatedAt);

public record PageRow(int Id, string Slug, string Title, string BodyHtml, bool IsPublished, DateTime UpdatedAt);

public record ZoneRow(
    int Id, string Name, decimal DeliveryFee, decimal FreeDeliveryThreshold,
    int EstimatedDays, bool IsActive, string? Pincodes);

public record DispatchRow(
    int OrderId, string OrderNumber, string CustomerName, string Pincode, int OrderStatus,
    DateTime PlacedAt, decimal GrandTotal, int? DeliveryId, string? AssigneeName,
    string? TrackingReference, int? DeliveryStatus);

public record StockRow(
    int VariantId, int ProductId, string ProductName, string CategoryName, string Sku, string Size,
    int StockQuantity, int ReservedQuantity, int AvailableStock, int ReorderLevel, bool IsActive, int Total);

public record InventorySummaryRow(int TotalSkus, int LowStock, int OutOfStock, int OnHand, int Reserved);

public record AdminOrderRow(
    int Id, string OrderNumber, DateTime PlacedAt, int Status, int PaymentStatus, int PaymentMethod,
    decimal GrandTotal, int ItemCount, string CustomerName, string CustomerMobile, string Pincode, int Total);

public record AdminOrderFilter(
    string? Search, OrderStatus? Status, PaymentStatus? PaymentStatus,
    DateTime? From, DateTime? To, int Page, int PageSize);

public record CustomerListRow(
    int Id, string FullName, string Mobile, string? Email, DateTime CreatedAt, bool IsActive,
    int OrderCount, decimal TotalSpent, int Total);

public record CustomerDetailRow(
    int Id, string FullName, string Mobile, string? Email, DateTime CreatedAt, bool IsActive,
    string Role, string? InternalNotes, int TotalOrders, decimal TotalSpent);

public record AdminUserRow(
    int Id, string FullName, string Mobile, string? Email, string Role, int RoleId, bool IsActive,
    DateTime CreatedAt, DateTime? LastLoginAt);

public record RoleRow(
    int Id, string Name, string? Description, bool IsSystem, string? Permissions, int UserCount);

public record PermissionRow(string Key, string Module, string Description);

public record PaymentRow(
    int Id, int OrderId, int Method, int Status, decimal Amount, string? GatewayOrderId,
    string? GatewayPaymentId, DateTime CreatedAt, DateTime? PaidAt);

public record ChartRow(string Label, decimal Value);
public record StatusCountRow(string Status, int Count);
public record LowStockRow(int VariantId, string ProductName, string Sku, int AvailableStock, int ReorderLevel);
public record TopProductRow(string Name, string Size, int Quantity, decimal Revenue);
public record PaymentBreakdownRow(string Method, int Count, decimal Amount);
public record StockMovementRow(DateTime Date, string Sku, string ProductName, string Type, int Quantity, int BalanceAfter, string? Reference);

public record DashboardData(
    decimal Sales, int OrderCount, int PendingCount, int CustomerCount,
    IReadOnlyList<LowStockRow> LowStock, IReadOnlyList<ChartRow> Trend,
    IReadOnlyList<StatusCountRow> Statuses, IReadOnlyList<SalesOrderSummary> RecentOrders);

public record SalesOrderSummary(int Id, string OrderNumber, DateTime PlacedAt, int Status, int PaymentStatus, int PaymentMethod, decimal GrandTotal, int ItemCount, string? FirstItemImage);

public record ReportData(
    decimal GrossSales, int OrderCount, decimal Refunded, int RefundCount,
    IReadOnlyList<ChartRow> Trend, IReadOnlyList<TopProductRow> TopProducts,
    IReadOnlyList<PaymentBreakdownRow> Payments, IReadOnlyList<StockMovementRow> Movements);

public record NewOrderLine(
    int? VariantId, int? ComboId, string ProductName, string VariantSize, string Sku,
    decimal UnitPrice, int Quantity, decimal LineTotal, string? ComboComponents, string? ImageUrl);

public record StockChange(int VariantId, int Quantity);

public record NewOrder(
    int UserId,
    int? CartId,
    int PaymentMethod,
    decimal SubTotal,
    decimal DiscountTotal,
    decimal DeliveryFee,
    decimal TaxTotal,
    decimal GrandTotal,
    int? CouponId,
    string? CouponCode,
    string? IdempotencyKey,
    string? Notes,
    string RecipientName,
    string Phone,
    string Line1,
    string? Line2,
    string? Landmark,
    string City,
    string State,
    string Pincode,
    string? GatewayOrderId,
    DateTime PlacedAt,
    IReadOnlyList<NewOrderLine> Lines,
    IReadOnlyList<StockChange> StockChanges);

public class StockConflictException() : Exception("One or more items just went out of stock.");
