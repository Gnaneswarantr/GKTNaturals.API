using GktNaturals.Api.DAL.Models;
using GktNaturals.Api.Domain;

namespace GktNaturals.Api.DAL;

public interface IUserRepository
{
    Task<bool> MobileExistsAsync(string mobile, CancellationToken ct = default);
    Task<bool> EmailExistsAsync(string email, int? excludeUserId, CancellationToken ct = default);
    Task<User?> GetByMobileOrEmailAsync(string mobile, string email, CancellationToken ct = default);
    Task<User?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<User?> GetByRefreshTokenHashAsync(string hash, CancellationToken ct = default);
    Task<Role?> GetRoleByNameAsync(string name, CancellationToken ct = default);
    Task<Role?> GetRoleByIdAsync(int id, CancellationToken ct = default);
    Task<string[]> GetPermissionsAsync(int roleId, CancellationToken ct = default);
    Task<int> CreateUserAsync(User user, CancellationToken ct = default);
    Task UpdateUserAsync(User user, bool updatePassword, bool clearRefreshToken, CancellationToken ct = default);
    Task MarkLoginAsync(int userId, CancellationToken ct = default);
    Task SaveRefreshTokenAsync(int userId, string hash, DateTime expiresAt, CancellationToken ct = default);
    Task ClearRefreshTokenAsync(int userId, CancellationToken ct = default);
    Task UpdateProfileAsync(int userId, string fullName, string? email, CancellationToken ct = default);
    Task UpdatePasswordAsync(int userId, string passwordHash, bool clearRefreshToken, CancellationToken ct = default);

    Task<IReadOnlyList<CustomerAddress>> GetAddressesAsync(int userId, CancellationToken ct = default);
    Task<CustomerAddress?> GetAddressAsync(int id, int userId, CancellationToken ct = default);
    Task<CustomerAddress?> GetDefaultAddressAsync(int userId, CancellationToken ct = default);
    Task<bool> HasAddressesAsync(int userId, CancellationToken ct = default);
    Task<int> CreateAddressAsync(CustomerAddress address, CancellationToken ct = default);
    Task UpdateAddressAsync(CustomerAddress address, CancellationToken ct = default);
    Task DeleteAddressAsync(int id, CancellationToken ct = default);
    Task ClearDefaultAddressAsync(int userId, int? exceptId, CancellationToken ct = default);
    Task SetDefaultAddressAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<WishlistItem>> GetWishlistAsync(int userId, CancellationToken ct = default);
    Task<bool> WishlistExistsAsync(int userId, int productId, CancellationToken ct = default);
    Task AddWishlistAsync(int userId, int productId, CancellationToken ct = default);
    Task RemoveWishlistAsync(int userId, int productId, CancellationToken ct = default);
    Task<int> CountWishlistAsync(int userId, CancellationToken ct = default);
    Task<(int Total, int Active, int Delivered)> GetOrderCountsAsync(int userId, CancellationToken ct = default);

    Task<PagedRows<CustomerListRow>> ListCustomersAsync(string? search, int page, int pageSize, CancellationToken ct = default);
    Task<CustomerDetailRow?> GetCustomerAsync(int id, CancellationToken ct = default);
    Task UpdateCustomerStatusAsync(int id, bool isActive, string? notes, CancellationToken ct = default);

    Task<IReadOnlyList<AdminUserRow>> ListStaffAsync(CancellationToken ct = default);
    Task<bool> RoleExistsAsync(int roleId, CancellationToken ct = default);
    Task<IReadOnlyList<RoleRow>> ListRolesAsync(CancellationToken ct = default);
    Task<int> CreateRoleAsync(string name, string? description, IReadOnlyList<string> permissions, CancellationToken ct = default);
    Task UpdateRoleAsync(int id, string name, string? description, IReadOnlyList<string> permissions, CancellationToken ct = default);
    Task<IReadOnlyList<PermissionRow>> ListPermissionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<string>> ListPermissionKeysAsync(CancellationToken ct = default);
}

public interface ICartRepository
{
    Task<Cart?> GetByUserIdAsync(int userId, CancellationToken ct = default);
    Task<Cart?> GetByKeyAsync(string cartKey, CancellationToken ct = default);
    Task<Cart?> GetByIdAsync(int cartId, CancellationToken ct = default);
    Task<Cart> CreateAsync(string cartKey, int? userId, CancellationToken ct = default);
    Task ClaimAsync(int cartId, int userId, CancellationToken ct = default);
    Task<IReadOnlyList<CartLineRow>> GetLinesAsync(int cartId, CancellationToken ct = default);
    Task<int> AddItemAsync(int cartId, int? variantId, int? comboId, int quantity, CancellationToken ct = default);
    Task UpdateQuantityAsync(int itemId, int quantity, CancellationToken ct = default);
    Task DeleteItemAsync(int itemId, CancellationToken ct = default);
    Task ClearItemsAsync(int cartId, CancellationToken ct = default);
    Task SetCouponAsync(int cartId, string? code, CancellationToken ct = default);
    Task TouchAsync(int cartId, CancellationToken ct = default);
    Task DeleteAsync(int cartId, CancellationToken ct = default);
}

public interface ICatalogRepository
{
    Task<IReadOnlyList<CategoryRow>> GetCategoriesAsync(bool activeOnly, CancellationToken ct = default);
    Task<CategoryRow?> GetCategoryBySlugAsync(string slug, CancellationToken ct = default);
    Task<CategoryRow?> GetCategoryByIdAsync(int id, CancellationToken ct = default);
    Task<bool> CategorySlugExistsAsync(string slug, int? excludeId, CancellationToken ct = default);
    Task<bool> CategoryExistsAsync(int id, CancellationToken ct = default);
    Task<int> CountCategoryProductsAsync(int categoryId, CancellationToken ct = default);
    Task<int> CreateCategoryAsync(ProductCategory category, CancellationToken ct = default);
    Task UpdateCategoryAsync(ProductCategory category, CancellationToken ct = default);
    Task DeleteCategoryAsync(int id, CancellationToken ct = default);

    Task<PagedRows<ProductCardRow>> SearchProductsAsync(
        string? category, string? search, string? size, decimal? minPrice, decimal? maxPrice,
        bool? inStock, string? sort, int page, int pageSize, CancellationToken ct = default);
    Task<ProductHeaderRow?> GetProductBySlugAsync(string slug, CancellationToken ct = default);
    Task<ProductHeaderRow?> GetProductByIdAsync(int id, CancellationToken ct = default);
    Task<PagedRows<AdminProductRow>> ListAdminProductsAsync(
        string? search, int? categoryId, bool? active, int page, int pageSize, CancellationToken ct = default);
    Task<IReadOnlyList<VariantRow>> GetVariantsAsync(int productId, bool activeOnly, CancellationToken ct = default);
    Task<VariantRow?> GetVariantByIdAsync(int variantId, CancellationToken ct = default);
    Task<IReadOnlyList<VariantRow>> GetVariantsForProductsAsync(IReadOnlyCollection<int> productIds, CancellationToken ct = default);
    Task<IReadOnlyList<ImageRow>> GetImagesAsync(IReadOnlyCollection<int> productIds, CancellationToken ct = default);
    Task<int> CreateProductAsync(Product product, IReadOnlyList<ProductVariant> variants, IReadOnlyList<ProductImage> images, CancellationToken ct = default);
    Task UpdateProductAsync(Product product, IReadOnlyList<ProductVariant> upserts, IReadOnlyList<ProductImage> images, CancellationToken ct = default);
    Task<IReadOnlyList<int>> RemoveVariantsAsync(int productId, IReadOnlyCollection<int> keepVariantIds, CancellationToken ct = default);
    Task DeactivateProductAsync(int id, CancellationToken ct = default);
    Task<bool> ProductSlugExistsAsync(string slug, int? excludeId, CancellationToken ct = default);
    Task<bool> SkuExistsAsync(string sku, int? excludeVariantId, CancellationToken ct = default);
    Task<bool> ProductExistsAsync(int id, CancellationToken ct = default);
    Task<bool> VariantExistsAsync(int id, CancellationToken ct = default);
    Task<int> CountVariantsAsync(IReadOnlyCollection<int> variantIds, CancellationToken ct = default);
    Task<bool> VariantReferencedAsync(int variantId, CancellationToken ct = default);

    Task<IReadOnlyList<ProductReview>> GetApprovedReviewsAsync(int productId, CancellationToken ct = default);
    Task<bool> ReviewExistsAsync(int productId, int userId, CancellationToken ct = default);
    Task<int?> GetDeliveredOrderForProductAsync(int userId, int productId, CancellationToken ct = default);
    Task CreateReviewAsync(ProductReview review, CancellationToken ct = default);
    Task<IReadOnlyList<ReviewRow>> ListReviewsAsync(int? status, CancellationToken ct = default);
    Task<bool> SetReviewStatusAsync(int id, int status, CancellationToken ct = default);
    Task<bool> IsWishlistedAsync(int userId, int productId, CancellationToken ct = default);

    Task<IReadOnlyList<ComboRow>> GetCombosAsync(bool activeOnly, bool activeWindowOnly, CancellationToken ct = default);
    Task<ComboRow?> GetComboByIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<ComboItemRow>> GetComboItemsAsync(IReadOnlyCollection<int> comboIds, CancellationToken ct = default);
    Task<ComboItemRow?> GetComboForCartAsync(int comboId, CancellationToken ct = default);
    Task<bool> ComboSlugExistsAsync(string slug, int? excludeId, CancellationToken ct = default);
    Task<int> CreateComboAsync(Combo combo, IReadOnlyList<ComboItem> items, CancellationToken ct = default);
    Task UpdateComboAsync(Combo combo, IReadOnlyList<ComboItem> items, CancellationToken ct = default);
    Task DeactivateComboAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<Banner>> GetBannersAsync(bool activeOnly, bool activeWindowOnly, CancellationToken ct = default);
    Task<int> CreateBannerAsync(Banner banner, CancellationToken ct = default);
    Task<bool> UpdateBannerAsync(Banner banner, CancellationToken ct = default);
    Task<bool> DeleteBannerAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<PageRow>> GetPagesAsync(CancellationToken ct = default);
    Task<PageRow?> GetPageByIdAsync(int id, CancellationToken ct = default);
    Task<PageRow?> GetPageBySlugAsync(string slug, CancellationToken ct = default);
    Task<bool> PageSlugExistsAsync(string slug, int? excludeId, CancellationToken ct = default);
    Task<int> CreatePageAsync(StaticPage page, CancellationToken ct = default);
    Task<bool> UpdatePageAsync(StaticPage page, CancellationToken ct = default);
    Task<bool> DeletePageAsync(int id, CancellationToken ct = default);

    Task<int> CreateEnquiryAsync(ContactEnquiry enquiry, CancellationToken ct = default);
    Task<IReadOnlyList<EnquiryRow>> ListEnquiriesAsync(int? status, CancellationToken ct = default);
    Task<bool> SetEnquiryStatusAsync(int id, int status, CancellationToken ct = default);

    Task<IReadOnlyList<Coupon>> GetCouponsAsync(CancellationToken ct = default);
    Task<Coupon?> GetCouponByCodeAsync(string code, CancellationToken ct = default);
    Task<Coupon?> GetCouponByIdAsync(int id, CancellationToken ct = default);
    Task<bool> CouponCodeExistsAsync(string code, int? excludeId, CancellationToken ct = default);
    Task<int> CountCouponUsageAsync(int couponId, int? userId, CancellationToken ct = default);
    Task<int> CreateCouponAsync(Coupon coupon, CancellationToken ct = default);
    Task UpdateCouponAsync(Coupon coupon, CancellationToken ct = default);
    Task DeactivateCouponAsync(int id, CancellationToken ct = default);

    Task<ZoneRow?> ResolveZoneAsync(string pincode, CancellationToken ct = default);
    Task<ZoneRow?> GetZoneByIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<ZoneRow>> GetZonesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetConflictingPincodesAsync(
        IReadOnlyCollection<string> pincodes, int? excludeZoneId, CancellationToken ct = default);
    Task<int> CreateZoneAsync(DeliveryZone zone, CancellationToken ct = default);
    Task<bool> UpdateZoneAsync(DeliveryZone zone, CancellationToken ct = default);
    Task<bool> DeleteZoneAsync(int id, CancellationToken ct = default);
}

public interface IOrderRepository
{
    Task<SalesOrder?> GetByIdAsync(int orderId, CancellationToken ct = default);
    Task<SalesOrder?> GetForUserAsync(int userId, int orderId, CancellationToken ct = default);
    Task<SalesOrder?> GetByIdempotencyKeyAsync(int userId, string key, CancellationToken ct = default);
    Task<PagedRows<SalesOrder>> ListForUserAsync(int userId, OrderStatus? status, int page, int pageSize, CancellationToken ct = default);
    Task<PagedRows<AdminOrderRow>> ListAdminAsync(AdminOrderFilter filter, CancellationToken ct = default);
    Task<int> CreateAsync(NewOrder order, CancellationToken ct = default);
    Task AddHistoryAsync(int orderId, OrderStatus status, string? note, int? actorId, CancellationToken ct = default);
    Task ChangeStatusAsync(int orderId, OrderStatus status, string? note, int? actorId, bool markDelivered, bool markPaidAsCod, CancellationToken ct = default);
    Task RestockAsync(IReadOnlyList<StockChange> changes, string reference, int actorId, CancellationToken ct = default);
    Task SetCancelledAsync(int orderId, string reason, bool refund, CancellationToken ct = default);
    Task<Delivery?> GetDeliveryAsync(int orderId, CancellationToken ct = default);
    Task<IReadOnlyList<Delivery>> ListDeliveriesAsync(CancellationToken ct = default);
    Task UpsertDeliveryAsync(int orderId, DeliveryStatus status, string? assigneeName, string? assigneePhone, string? trackingReference, CancellationToken ct = default);
    Task<IReadOnlyList<DispatchRow>> GetDispatchAsync(CancellationToken ct = default);
    Task<IReadOnlyList<SalesOrder>> GetOrdersForExportAsync(DateTime start, DateTime end, CancellationToken ct = default);
    Task<Payment?> GetPaymentByGatewayOrderAsync(string gatewayOrderId, CancellationToken ct = default);
    Task<int> CreatePaymentAsync(Payment payment, CancellationToken ct = default);
    Task UpdatePaymentAsync(Payment payment, CancellationToken ct = default);
    Task SettlePaymentAsync(int paymentId, int orderId, int newOrderStatus, int paymentStatus, string? historyNote, CancellationToken ct = default);
}

public interface IInventoryRepository
{
    Task<PagedRows<StockRow>> ListAsync(string? search, bool? lowStock, int page, int pageSize, CancellationToken ct = default);
    Task<InventorySummaryRow> SummaryAsync(CancellationToken ct = default);
    Task<StockRow?> GetVariantAsync(int variantId, CancellationToken ct = default);
    Task<bool> TryAdjustStockAsync(int variantId, int delta, CancellationToken ct = default);
    Task<int> GetStockAsync(int variantId, CancellationToken ct = default);
    Task AddTransactionAsync(StockTransaction transaction, CancellationToken ct = default);
    Task<IReadOnlyList<StockTransaction>> HistoryAsync(int? variantId, int take, CancellationToken ct = default);
}

public interface ISettingsRepository
{
    Task<Dictionary<string, string>> GetAllAsync(CancellationToken ct = default);
    Task SaveAsync(IReadOnlyDictionary<string, string> values, CancellationToken ct = default);
    Task AddAuditAsync(AuditLog log, CancellationToken ct = default);
    Task<PagedRows<AuditLog>> ListAuditAsync(int page, int pageSize, CancellationToken ct = default);
}

public interface IReportRepository
{
    Task<DashboardData> GetDashboardAsync(DateTime start, DateTime end, CancellationToken ct = default);
    Task<ReportData> GetReportAsync(DateTime start, DateTime end, CancellationToken ct = default);
}
