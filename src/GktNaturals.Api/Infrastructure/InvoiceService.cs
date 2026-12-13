using System.Net;
using System.Text;
using GktNaturals.Api.Domain;

namespace GktNaturals.Api.Infrastructure;

public static class InvoiceService
{
    public static string BuildHtml(SalesOrder order, string storeName, string storeAddress, string supportEmail, string supportPhone, decimal taxPercent)
    {
        static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);

        var rows = new StringBuilder();
        foreach (var item in order.Items)
        {
            var name = E(item.ProductName);
            var meta = E($"{item.VariantSize} · {item.Sku}");
            var price = item.UnitPrice.ToString("0.00");
            var qty = item.Quantity;
            var line = item.LineTotal.ToString("0.00");
            rows.Append($"""<tr><td>{name}<div class="muted">{meta}</div></td><td class="num">₹{price}</td><td class="num">{qty}</td><td class="num">₹{line}</td></tr>""");
        }

        var couponSuffix = string.IsNullOrEmpty(order.CouponCode) ? string.Empty : $" ({E(order.CouponCode)})";
        var percentLabel = taxPercent.ToString("0.##");

        return $$"""
            <!doctype html>
            <html lang="en">
            <head>
            <meta charset="utf-8" />
            <title>Invoice {{E(order.OrderNumber)}}</title>
            <style>
              body { font-family: "Segoe UI", Arial, sans-serif; color: #22301f; background: #fffdf5; padding: 32px; }
              .sheet { max-width: 820px; margin: 0 auto; background: #fff; padding: 36px; border: 1px solid #e6e0cd; border-radius: 12px; }
              h1 { color: #275b2e; margin: 0 0 4px; font-size: 24px; }
              .muted { color: #6b7261; font-size: 12px; }
              .grid { display: flex; justify-content: space-between; gap: 24px; margin: 24px 0; }
              table { width: 100%; border-collapse: collapse; margin-top: 12px; }
              th { text-align: left; font-size: 12px; text-transform: uppercase; letter-spacing: .06em; color: #6b7261; border-bottom: 1px solid #e6e0cd; padding: 10px 8px; }
              td { padding: 10px 8px; border-bottom: 1px solid #f1ecdd; vertical-align: top; }
              .num { text-align: right; white-space: nowrap; }
              .totals { margin-left: auto; width: 280px; margin-top: 16px; }
              .totals div { display: flex; justify-content: space-between; padding: 6px 0; }
              .totals .grand { border-top: 1px solid #275b2e; font-weight: 700; color: #275b2e; margin-top: 6px; padding-top: 10px; }
              .badge { display: inline-block; padding: 4px 10px; border-radius: 999px; background: #eef4e6; color: #275b2e; font-size: 12px; font-weight: 600; }
              @media print { body { background: #fff; padding: 0; } .sheet { border: none; } }
            </style>
            </head>
            <body>
              <div class="sheet">
                <h1>{{E(storeName)}}</h1>
                <div class="muted">{{E(storeAddress)}}<br />{{E(supportEmail)}} · {{E(supportPhone)}}</div>
                <div class="grid">
                  <div>
                    <div class="muted">Invoice for</div>
                    <strong>{{E(order.RecipientName)}}</strong>
                    <div class="muted">{{E(order.Line1)}} {{E(order.Line2)}}<br />{{E(order.City)}}, {{E(order.State)}} — {{E(order.Pincode)}}<br />{{E(order.Phone)}}</div>
                  </div>
                  <div class="num">
                    <div class="muted">Order</div>
                    <strong>{{E(order.OrderNumber)}}</strong>
                    <div class="muted">{{order.PlacedAt.ToLocalTime().ToString("dd MMM yyyy, h:mm tt")}}</div>
                    <div class="badge">{{E(order.Status.ToString())}} · {{E(order.PaymentStatus.ToString())}}</div>
                  </div>
                </div>
                <table>
                  <thead><tr><th>Item</th><th class="num">Price</th><th class="num">Qty</th><th class="num">Amount</th></tr></thead>
                  <tbody>{{rows}}</tbody>
                </table>
                <div class="totals">
                  <div><span>Subtotal</span><span>₹{{order.SubTotal.ToString("0.00")}}</span></div>
                  <div><span>Discount{{couponSuffix}}</span><span>−₹{{order.DiscountTotal.ToString("0.00")}}</span></div>
                  <div><span>Delivery</span><span>₹{{order.DeliveryFee.ToString("0.00")}}</span></div>
                  <div><span>GST ({{percentLabel}}%)</span><span>₹{{order.TaxTotal.ToString("0.00")}}</span></div>
                  <div class="grand"><span>Total paid</span><span>₹{{order.GrandTotal.ToString("0.00")}}</span></div>
                </div>
                <p class="muted">This is a computer-generated invoice for {{E(order.OrderNumber)}}. For assistance write to {{E(supportEmail)}}.</p>
              </div>
            </body>
            </html>
            """;
    }
}
