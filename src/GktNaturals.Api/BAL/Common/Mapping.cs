using GktNaturals.Api.Contracts;
using GktNaturals.Api.DAL.Models;
using GktNaturals.Api.Domain;

namespace GktNaturals.Api.BAL.Common;

public static class Mapping
{
    public static AddressDto ToDto(this CustomerAddress a) => new(
        a.Id, a.RecipientName, a.Phone, a.Line1, a.Line2, a.Landmark, a.City, a.State, a.Pincode, a.IsDefault);

    public static VariantDto ToDto(this VariantRow v) => new(
        v.Id, v.Sku, v.Size, v.Volume, v.Unit, v.Mrp, v.SalePrice, v.StockQuantity, v.ReservedQuantity,
        v.AvailableStock, v.ReorderLevel, v.IsActive);

    public static ImageDto ToDto(this ImageRow i) => new(i.Id, i.Url, i.AltText, i.DisplayOrder, i.IsPrimary);

    public static ReviewDto ToDto(this ProductReview r) => new(
        r.Id, r.CustomerName, r.Rating, r.Comment, r.CreatedAt, r.Status.ToString());

    public static OrderSummaryDto ToSummary(this SalesOrder o) => new(
        o.Id, o.OrderNumber, o.PlacedAt, o.Status.ToString(), o.PaymentStatus.ToString(), o.PaymentMethod.ToString(),
        o.GrandTotal, o.Items.Sum(i => i.Quantity), o.Items.Select(i => i.ImageUrl).FirstOrDefault(i => i is not null));

    public static OrderDetailDto ToDetail(this SalesOrder o) => new(
        o.Id,
        o.OrderNumber,
        o.PlacedAt,
        o.Status.ToString(),
        o.PaymentStatus.ToString(),
        o.PaymentMethod.ToString(),
        o.SubTotal,
        o.DiscountTotal,
        o.DeliveryFee,
        o.TaxTotal,
        o.GrandTotal,
        o.CouponCode,
        o.Items.Select(i => new OrderLineDto(i.Id, i.ProductName, i.VariantSize, i.Sku, i.UnitPrice, i.Quantity,
            i.LineTotal, i.ImageUrl, i.ComboComponents)).ToArray(),
        new AddressDto(0, o.RecipientName, o.Phone, o.Line1, o.Line2, o.Landmark, o.City, o.State, o.Pincode, false),
        o.StatusHistory.OrderBy(h => h.ChangedAt)
            .Select(h => new OrderTimelineDto(h.Status.ToString(), h.Note, h.ChangedAt)).ToArray(),
        o.Payments.OrderBy(p => p.CreatedAt)
            .Select(p => new PaymentDto(p.Id, p.Method.ToString(), p.Status.ToString(), p.Amount,
                p.GatewayOrderId, p.CreatedAt, p.PaidAt)).ToArray(),
        o.StatusHistory.OrderByDescending(h => h.ChangedAt).Select(h => h.Note)
            .FirstOrDefault(n => n is not null && n.StartsWith("Tracking:")),
        o.CancellationReason);

    public static PaymentDto ToDto(this Payment p) => new(
        p.Id, p.Method.ToString(), p.Status.ToString(), p.Amount, p.GatewayOrderId, p.CreatedAt, p.PaidAt);

    public static OrderSummaryDto ToSummary(this SalesOrderSummary s) => new(
        s.Id, s.OrderNumber, s.PlacedAt, ((OrderStatus)s.Status).ToString(), ((PaymentStatus)s.PaymentStatus).ToString(),
        ((PaymentMethod)s.PaymentMethod).ToString(), s.GrandTotal, s.ItemCount, s.FirstItemImage);
}
