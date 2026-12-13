using GktNaturals.Api.Contracts;

namespace GktNaturals.Api.BAL.Common;

public record AdminOrderListItem(
    int Id, string OrderNumber, DateTime PlacedAt, string Status, string PaymentStatus, string PaymentMethod,
    decimal GrandTotal, int ItemCount, string CustomerName, string CustomerMobile, string Pincode);

public record AdminOrderCustomer(int Id, string FullName, string Mobile, string? Email);

public record AdminOrderDelivery(
    int Id, string Status, string? AssigneeName, string? AssigneePhone, string? TrackingReference,
    string? Zone, DateTime? DispatchedAt, DateTime? DeliveredAt);

public record AdminOrderDetail(
    OrderDetailDto Order, AdminOrderCustomer Customer, AdminOrderDelivery? Delivery);

public record AdminReviewRow(
    int Id, string Product, string ProductSlug, string Customer, int Rating, string Comment,
    DateTime CreatedAt, string Status);

public record AdminEnquiryRow(
    int Id, string Name, string Phone, string? Email, string Message, string Status, DateTime CreatedAt);

public record AdminPageListItem(int Id, string Slug, string Title, bool IsPublished, DateTime UpdatedAt);

public record AdminPageDetail(int Id, string Slug, string Title, string BodyHtml, bool IsPublished, DateTime UpdatedAt);

public record InventoryPage(InventorySummaryDto Summary, Paginated<StockRowDto> Items);

public record DashboardResult(
    AdminDashboardDto Dashboard);

public record PaymentWebhookResult(string Status, int? OrderId);
