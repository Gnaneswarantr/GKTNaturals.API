namespace GktNaturals.Api.Contracts;

public record RegisterRequest(string FullName, string Mobile, string? Email, string Password, string? CartKey);
public record LoginRequest(string MobileOrEmail, string Password, string? CartKey);
public record RefreshRequest(string RefreshToken);
public record AuthResponse(string AccessToken, string RefreshToken, DateTime ExpiresAt, UserProfileDto User);
public record UserProfileDto(int Id, string FullName, string Mobile, string? Email, string Role, string[] Permissions);
public record ChangePasswordRequest(string CurrentPassword, string NewPassword);
public record ProfileUpdateRequest(string FullName, string? Email);

public record CategoryDto(int Id, string Name, string Slug, string? Description, string? ImageUrl, int DisplayOrder, bool IsActive, int ProductCount);
public record ImageDto(int Id, string Url, string? AltText, int DisplayOrder, bool IsPrimary);
public record VariantDto(int Id, string Sku, string Size, decimal Volume, string Unit, decimal Mrp, decimal SalePrice, int StockQuantity, int ReservedQuantity, int AvailableStock, int ReorderLevel, bool IsActive);
public record ProductCardDto(int Id, string Name, string Slug, string CategoryName, string CategorySlug, string? ImageUrl, decimal Price, decimal Mrp, int AvailableStock, string DefaultSize, int DefaultVariantId, string[] Sizes, decimal? Rating, int ReviewCount, bool IsFeatured);
public record ProductDetailDto(int Id, string Name, string Slug, string CategoryName, string CategorySlug, string ShortDescription, string Description, string? Ingredients, string? UsageStorage, ImageDto[] Images, VariantDto[] Variants, decimal? Rating, int ReviewCount, bool IsActive, bool IsFeatured, ReviewDto[] Reviews, bool IsWishlisted);
public record ReviewDto(int Id, string CustomerName, int Rating, string Comment, DateTime CreatedAt, string Status);
public record BannerDto(int Id, string Title, string? Subtitle, string? DesktopImageUrl, string? MobileImageUrl, string? CtaLabel, string? CtaUrl, int DisplayOrder, bool IsActive, DateTime? StartsAt, DateTime? EndsAt);
public record ComboLineDto(int VariantId, string ProductName, string Size, int Quantity);
public record ComboDto(int Id, string Name, string Slug, string? Description, string? ImageUrl, decimal ComboPrice, decimal RegularPrice, decimal Savings, bool IsAvailable, ComboLineDto[] Items);
public record StaticPageDto(string Slug, string Title, string BodyHtml);

public record AddCartItemRequest(int? VariantId, int? ComboId, int Quantity);
public record UpdateCartItemRequest(int Quantity);
public record ApplyCouponRequest(string? Code);
public record CartLineDto(int Id, string Type, int? VariantId, int? ComboId, string Name, string Size, string? ImageUrl, decimal UnitPrice, int Quantity, decimal LineTotal, int AvailableStock, string? Note);
public record CartDto(string CartKey, CartLineDto[] Items, decimal SubTotal, decimal DiscountTotal, decimal DeliveryFee, decimal TaxTotal, decimal GrandTotal, string? CouponCode, string? CouponMessage, int ItemCount, decimal FreeDeliveryThreshold, decimal? AmountForFreeDelivery);
public record QuoteRequest(string? Pincode, string? CouponCode);

public record AddressDto(int Id, string RecipientName, string Phone, string Line1, string? Line2, string? Landmark, string City, string State, string Pincode, bool IsDefault);
public record AddressRequest(string RecipientName, string Phone, string Line1, string? Line2, string? Landmark, string City, string State, string Pincode, bool IsDefault);
public record ServiceabilityDto(bool IsServiceable, decimal DeliveryFee, decimal FreeDeliveryThreshold, int EstimatedDays, string? ZoneName);

public record CreateOrderRequest(int? AddressId, AddressRequest? NewAddress, string PaymentMethod, string? CouponCode, string? Notes, string? IdempotencyKey);
public record OrderSummaryDto(int Id, string OrderNumber, DateTime PlacedAt, string Status, string PaymentStatus, string PaymentMethod, decimal GrandTotal, int ItemCount, string? FirstItemImage);
public record OrderDetailDto(int Id, string OrderNumber, DateTime PlacedAt, string Status, string PaymentStatus, string PaymentMethod, decimal SubTotal, decimal DiscountTotal, decimal DeliveryFee, decimal TaxTotal, decimal GrandTotal, string? CouponCode, OrderLineDto[] Items, AddressDto ShippingAddress, OrderTimelineDto[] Timeline, PaymentDto[] Payments, string? TrackingReference, string? CancellationReason);
public record OrderLineDto(int Id, string ProductName, string VariantSize, string Sku, decimal UnitPrice, int Quantity, decimal LineTotal, string? ImageUrl, string? ComboComponents);
public record OrderTimelineDto(string Status, string? Note, DateTime ChangedAt);
public record PaymentDto(int Id, string Method, string Status, decimal Amount, string? GatewayOrderId, DateTime CreatedAt, DateTime? PaidAt);
public record PaymentInitiationDto(int PaymentId, string GatewayOrderId, decimal Amount, string UpiIntent, string SandboxConfirmUrl);

public record WishlistItemDto(int ProductId, string Name, string Slug, string? ImageUrl, decimal Price, bool InStock);
public record DashboardDto(string CustomerName, int TotalOrders, int ActiveOrders, int DeliveredOrders, int WishlistCount, OrderSummaryDto[] RecentOrders, AddressDto? DefaultAddress);

public record ReviewRequest(int Rating, string Comment);
public record EnquiryRequest(string Name, string Phone, string? Email, string Message);

public record AdminDashboardDto(decimal Sales, int Orders, int PendingOrders, int Customers, int LowStockCount, decimal AverageOrderValue, ChartPointDto[] SalesTrend, StatusCountDto[] StatusBreakdown, OrderSummaryDto[] RecentOrders, LowStockDto[] LowStock);
public record ChartPointDto(string Label, decimal Value);
public record StatusCountDto(string Status, int Count);
public record LowStockDto(int VariantId, string ProductName, string Sku, int AvailableStock, int ReorderLevel);
public record Paginated<T>(T[] Items, int Total, int Page, int PageSize);

public record CategoryRequest(string Name, string? Slug, string? Description, string? ImageUrl, int DisplayOrder, bool IsActive);
public record VariantRequest(int? Id, string Sku, string Size, decimal Volume, string Unit, decimal Mrp, decimal SalePrice, int StockQuantity, int ReorderLevel, bool IsActive);
public record ProductImageRequest(string Url, string? AltText, int DisplayOrder, bool IsPrimary);
public record AdminProductDto(int Id, string Name, string Slug, int CategoryId, string CategoryName, string ShortDescription, string Description, string? Ingredients, string? UsageStorage, bool IsActive, bool IsFeatured, DateTime CreatedAt, VariantDto[] Variants, ImageDto[] Images, decimal? Rating, int ReviewCount);
public record AdminProductRowDto(int Id, string Name, string Slug, string CategoryName, string? ImageUrl, int VariantCount, decimal MinPrice, int TotalStock, bool IsActive, bool IsFeatured);
public record ProductRequest(string Name, string? Slug, int CategoryId, string ShortDescription, string Description, string? Ingredients, string? UsageStorage, bool IsActive, bool IsFeatured, VariantRequest[] Variants, ProductImageRequest[] Images);
public record StockAdjustRequest(int VariantId, string MovementType, int Quantity, string? Reason, string? Reference);
public record StockRowDto(int VariantId, int ProductId, string ProductName, string CategoryName, string Sku, string Size, int StockQuantity, int ReservedQuantity, int AvailableStock, int ReorderLevel, bool IsActive);
public record InventorySummaryDto(int TotalSkus, int LowStock, int OutOfStock, int OnHand, int Reserved);

public record OrderStatusRequest(string Status, string? Note, string? TrackingReference, string? AssigneeName, string? AssigneePhone);
public record CustomerListItemDto(int Id, string FullName, string Mobile, string? Email, DateTime CreatedAt, bool IsActive, int OrderCount, decimal TotalSpent);
public record CustomerDetailDto(int Id, string FullName, string Mobile, string? Email, DateTime CreatedAt, bool IsActive, string Role, string? InternalNotes, AddressDto[] Addresses, OrderSummaryDto[] Orders, int TotalOrders, decimal TotalSpent);
public record CustomerStatusRequest(bool IsActive, string? InternalNotes);

public record CouponDto(int Id, string Code, string? Description, string Type, decimal Value, decimal MinimumOrderAmount, decimal? MaxDiscountAmount, DateTime StartsAt, DateTime? EndsAt, int? UsageLimit, int? PerCustomerLimit, bool IsActive, int UsageCount);
public record CouponRequest(string Code, string? Description, string Type, decimal Value, decimal MinimumOrderAmount, decimal? MaxDiscountAmount, DateTime StartsAt, DateTime? EndsAt, int? UsageLimit, int? PerCustomerLimit, bool IsActive);
public record ComboRequest(string Name, string? Slug, string? Description, string? ImageUrl, decimal ComboPrice, DateTime? StartsAt, DateTime? EndsAt, bool IsActive, ComboComponentRequest[] Items);
public record ComboComponentRequest(int ProductVariantId, int Quantity);
public record BannerRequest(string Title, string? Subtitle, string? DesktopImageUrl, string? MobileImageUrl, string? CtaLabel, string? CtaUrl, int DisplayOrder, DateTime? StartsAt, DateTime? EndsAt, bool IsActive);
public record StaticPageRequest(string Slug, string Title, string BodyHtml, bool IsPublished);
public record ReviewModerationRequest(string Status);

public record DeliveryZoneDto(int Id, string Name, decimal DeliveryFee, decimal FreeDeliveryThreshold, int EstimatedDays, bool IsActive, string[] Pincodes);
public record DeliveryZoneRequest(string Name, decimal DeliveryFee, decimal FreeDeliveryThreshold, int EstimatedDays, bool IsActive, string[] Pincodes);
public record DispatchItemDto(int OrderId, string OrderNumber, string CustomerName, string Pincode, string OrderStatus, DateTime PlacedAt, decimal GrandTotal, int? DeliveryId, string? AssigneeName, string? TrackingReference, string DeliveryStatus);
public record DispatchAssignRequest(int OrderId, string? AssigneeName, string? AssigneePhone, string? TrackingReference, string DeliveryStatus);

public record ReportDto(decimal GrossSales, decimal NetSales, int Orders, decimal AverageOrderValue, int Refunds, ChartPointDto[] SalesTrend, TopProductDto[] TopProducts, PaymentBreakdownDto[] Payments, StockMovementDto[] StockMovements);
public record TopProductDto(string Name, string Size, int Quantity, decimal Revenue);
public record PaymentBreakdownDto(string Method, int Count, decimal Amount);
public record StockMovementDto(DateTime Date, string Sku, string ProductName, string Type, int Quantity, int BalanceAfter, string? Reference);

public record AdminUserDto(int Id, string FullName, string Mobile, string? Email, string Role, int RoleId, bool IsActive, DateTime CreatedAt, DateTime? LastLoginAt);
public record AdminUserRequest(string FullName, string Mobile, string? Email, string? Password, int RoleId, bool IsActive);
public record RoleDto(int Id, string Name, string? Description, bool IsSystem, string[] Permissions, int UserCount);
public record RoleRequest(string Name, string? Description, string[] Permissions);
public record PermissionDto(string Key, string Module, string Description);
public record SettingsDto(Dictionary<string, string> Values);
public record AuditLogDto(int Id, string? UserName, string Action, string Entity, string? EntityId, string? Details, DateTime CreatedAt);
