using System.Data;
using Dapper;
using GktNaturals.Api.DAL.Models;
using GktNaturals.Api.Domain;

namespace GktNaturals.Api.DAL.Repositories;

public sealed class OrderRepository(IDbConnectionFactory factory) : IOrderRepository
{
    private const string OrderSelect = """
        SELECT o.Id, o.OrderNumber, o.UserId, o.Status, o.PaymentStatus, o.PaymentMethod, o.SubTotal,
               o.DiscountTotal, o.DeliveryFee, o.TaxTotal, o.GrandTotal, o.CouponId, o.CouponCode,
               o.IdempotencyKey, o.Notes, o.RecipientName, o.Phone, o.Line1, o.Line2, o.Landmark,
               o.City, o.State, o.Pincode, o.PlacedAt, o.DeliveredAt, o.CancelledAt, o.CancellationReason,
               u.FullName AS CustomerName, u.Mobile AS CustomerMobile, u.Email AS CustomerEmail
        FROM dbo.SalesOrders o
        INNER JOIN dbo.Users u ON u.Id = o.UserId
        """;

    private static async Task<SalesOrder?> LoadAsync(IDbConnection conn, string where, object param)
    {
        var order = await conn.QuerySingleOrDefaultAsync<SalesOrder>(OrderSelect + " WHERE " + where, param);
        if (order is null) return null;

        order.Items = (await conn.QueryAsync<SalesOrderItem>(
            "SELECT * FROM dbo.SalesOrderItems WHERE OrderId = @id ORDER BY Id", new { id = order.Id })).ToList();
        order.StatusHistory = (await conn.QueryAsync<OrderStatusHistory>(
            "SELECT * FROM dbo.OrderStatusHistories WHERE OrderId = @id ORDER BY ChangedAt", new { id = order.Id })).ToList();
        order.Payments = (await conn.QueryAsync<Payment>(
            "SELECT * FROM dbo.Payments WHERE OrderId = @id ORDER BY CreatedAt", new { id = order.Id })).ToList();
        return order;
    }

    public async Task<SalesOrder?> GetByIdAsync(int orderId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await LoadAsync(conn, "o.Id = @orderId", new { orderId });
    }

    public async Task<SalesOrder?> GetForUserAsync(int userId, int orderId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await LoadAsync(conn, "o.Id = @orderId AND o.UserId = @userId", new { orderId, userId });
    }

    public async Task<SalesOrder?> GetByIdempotencyKeyAsync(int userId, string key, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await LoadAsync(conn, "o.IdempotencyKey = @key AND o.UserId = @userId", new { key, userId });
    }

    public async Task<PagedRows<SalesOrder>> ListForUserAsync(
        int userId, OrderStatus? status, int page, int pageSize, CancellationToken ct = default)
    {
        using var conn = factory.Create();

        var total = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.SalesOrders WHERE UserId = @userId AND (@status IS NULL OR Status = @status)",
            new { userId, status = status is null ? (int?)null : (int)status });

        var orders = (await conn.QueryAsync<SalesOrder>(
            OrderSelect + """
             WHERE o.UserId = @userId AND (@status IS NULL OR o.Status = @status)
            ORDER BY o.PlacedAt DESC
            OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY
            """,
            new
            {
                userId,
                status = status is null ? (int?)null : (int)status,
                offset = (page - 1) * pageSize,
                pageSize
            })).ToList();

        if (orders.Count > 0)
        {
            var ids = orders.Select(o => o.Id).ToArray();
            var items = await conn.QueryAsync<SalesOrderItem>(
                "SELECT * FROM dbo.SalesOrderItems WHERE OrderId IN @ids", new { ids });
            foreach (var order in orders)
            {
                order.Items = items.Where(i => i.OrderId == order.Id).ToList();
            }
        }

        return new PagedRows<SalesOrder>(orders, total);
    }

    public async Task<PagedRows<AdminOrderRow>> ListAdminAsync(AdminOrderFilter filter, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        var rows = (await conn.QueryAsync<AdminOrderRow>(
            """
            SELECT o.Id, o.OrderNumber, o.PlacedAt, o.Status, o.PaymentStatus, o.PaymentMethod, o.GrandTotal,
                   (SELECT ISNULL(SUM(i.Quantity), 0) FROM dbo.SalesOrderItems i WHERE i.OrderId = o.Id) AS ItemCount,
                   u.FullName AS CustomerName, u.Mobile AS CustomerMobile, o.Pincode, COUNT(*) OVER() AS Total
            FROM dbo.SalesOrders o
            INNER JOIN dbo.Users u ON u.Id = o.UserId
            WHERE (@search IS NULL OR o.OrderNumber LIKE @pattern OR u.FullName LIKE @pattern
                   OR u.Mobile LIKE @pattern OR o.RecipientName LIKE @pattern)
              AND (@status IS NULL OR o.Status = @status)
              AND (@paymentStatus IS NULL OR o.PaymentStatus = @paymentStatus)
              AND (@from IS NULL OR o.PlacedAt >= @from)
              AND (@to IS NULL OR o.PlacedAt < @to)
            ORDER BY o.PlacedAt DESC
            OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY
            """,
            new
            {
                search = filter.Search,
                pattern = $"%{filter.Search}%",
                status = filter.Status is null ? (int?)null : (int)filter.Status,
                paymentStatus = filter.PaymentStatus is null ? (int?)null : (int)filter.PaymentStatus,
                from = filter.From,
                to = filter.To,
                offset = (filter.Page - 1) * filter.PageSize,
                pageSize = filter.PageSize
            })).ToList();

        return new PagedRows<AdminOrderRow>(rows, rows.FirstOrDefault()?.Total ?? 0);
    }

    public async Task<int> CreateAsync(NewOrder order, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        conn.Open();
        using var tx = conn.BeginTransaction();

        try
        {
            var tempNumber = ($"TMP-{Guid.NewGuid():N}")[..24];

            var orderId = await conn.ExecuteScalarAsync<int>(
                """
                INSERT INTO dbo.SalesOrders
                    (OrderNumber, UserId, Status, PaymentStatus, PaymentMethod, SubTotal, DiscountTotal, DeliveryFee,
                     TaxTotal, GrandTotal, CouponId, CouponCode, IdempotencyKey, Notes, RecipientName, Phone, Line1,
                     Line2, Landmark, City, State, Pincode, PlacedAt)
                VALUES (@tempNumber, @UserId, 1, 1, @PaymentMethod, @SubTotal, @DiscountTotal, @DeliveryFee,
                        @TaxTotal, @GrandTotal, @CouponId, @CouponCode, @IdempotencyKey, @Notes, @RecipientName, @Phone,
                        @Line1, @Line2, @Landmark, @City, @State, @Pincode, @PlacedAt);
                SELECT CAST(SCOPE_IDENTITY() AS INT);
                """,
                new
                {
                    tempNumber,
                    order.UserId,
                    order.PaymentMethod,
                    order.SubTotal,
                    order.DiscountTotal,
                    order.DeliveryFee,
                    order.TaxTotal,
                    order.GrandTotal,
                    order.CouponId,
                    order.CouponCode,
                    order.IdempotencyKey,
                    order.Notes,
                    order.RecipientName,
                    order.Phone,
                    order.Line1,
                    order.Line2,
                    order.Landmark,
                    order.City,
                    order.State,
                    order.Pincode,
                    order.PlacedAt
                }, tx);

            var orderNumber = $"{order.PlacedAt:yyMMdd}{orderId:D5}";
            await conn.ExecuteAsync("UPDATE dbo.SalesOrders SET OrderNumber = @orderNumber WHERE Id = @orderId",
                new { orderNumber, orderId }, tx);

            foreach (var line in order.Lines)
            {
                await conn.ExecuteAsync(
                    """
                    INSERT INTO dbo.SalesOrderItems
                        (OrderId, ProductVariantId, ComboId, ProductName, VariantSize, Sku, UnitPrice, Quantity,
                         LineTotal, ComboComponents, ImageUrl)
                    VALUES (@orderId, @VariantId, @ComboId, @ProductName, @VariantSize, @Sku, @UnitPrice, @Quantity,
                            @LineTotal, @ComboComponents, @ImageUrl)
                    """,
                    new
                    {
                        orderId,
                        line.VariantId,
                        line.ComboId,
                        line.ProductName,
                        line.VariantSize,
                        line.Sku,
                        line.UnitPrice,
                        line.Quantity,
                        line.LineTotal,
                        line.ComboComponents,
                        line.ImageUrl
                    }, tx);
            }

            await conn.ExecuteAsync(
                """
                INSERT INTO dbo.OrderStatusHistories (OrderId, Status, Note, ChangedByUserId, ChangedAt)
                VALUES (@orderId, 1, 'Order placed.', @userId, @now)
                """, new { orderId, userId = order.UserId, now = DateTime.UtcNow }, tx);

            if (order.CouponId is int couponId)
            {
                await conn.ExecuteAsync(
                    """
                    INSERT INTO dbo.CouponUsages (CouponId, UserId, OrderId, DiscountAmount, UsedAt)
                    VALUES (@couponId, @userId, @orderId, @discount, @now)
                    """,
                    new { couponId, userId = order.UserId, orderId, discount = order.DiscountTotal, now = DateTime.UtcNow }, tx);
            }

            foreach (var change in order.StockChanges)
            {
                var affected = await conn.ExecuteAsync(
                    """
                    UPDATE dbo.ProductVariants SET StockQuantity = StockQuantity - @quantity
                    WHERE Id = @variantId AND StockQuantity >= @quantity
                    """, new { variantId = change.VariantId, quantity = change.Quantity }, tx);

                if (affected == 0) throw new StockConflictException();

                var balance = await conn.ExecuteScalarAsync<int>(
                    "SELECT StockQuantity FROM dbo.ProductVariants WHERE Id = @variantId",
                    new { variantId = change.VariantId }, tx);

                await conn.ExecuteAsync(
                    """
                    INSERT INTO dbo.StockTransactions
                        (ProductVariantId, Type, Quantity, BalanceAfter, Reference, Reason, UserId, CreatedAt)
                    VALUES (@variantId, 3, @quantity, @balance, @reference, 'Order placed', @userId, @now)
                    """,
                    new
                    {
                        variantId = change.VariantId,
                        quantity = -change.Quantity,
                        balance,
                        reference = orderNumber,
                        userId = order.UserId,
                        now = DateTime.UtcNow
                    }, tx);
            }

            await conn.ExecuteAsync(
                """
                INSERT INTO dbo.Payments (OrderId, Method, Status, Amount, GatewayOrderId, CreatedAt)
                VALUES (@orderId, @method, 1, @amount, @gatewayOrderId, @now)
                """,
                new
                {
                    orderId,
                    method = order.PaymentMethod,
                    amount = order.GrandTotal,
                    gatewayOrderId = order.GatewayOrderId,
                    now = DateTime.UtcNow
                }, tx);

            if (order.CartId is int cartId)
            {
                await conn.ExecuteAsync("DELETE FROM dbo.CartItems WHERE CartId = @cartId", new { cartId }, tx);
            }

            tx.Commit();
            return orderId;
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    public async Task AddHistoryAsync(
        int orderId, OrderStatus status, string? note, int? actorId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync(
            """
            INSERT INTO dbo.OrderStatusHistories (OrderId, Status, Note, ChangedByUserId, ChangedAt)
            VALUES (@orderId, @status, @note, @actorId, @now)
            """, new { orderId, status = (int)status, note, actorId, now = DateTime.UtcNow });
    }

    public async Task ChangeStatusAsync(
        int orderId, OrderStatus status, string? note, int? actorId, bool markDelivered, bool markPaidAsCod,
        CancellationToken ct = default)
    {
        using var conn = factory.Create();
        conn.Open();
        using var tx = conn.BeginTransaction();

        await conn.ExecuteAsync(
            """
            UPDATE dbo.SalesOrders
            SET Status = @status,
                DeliveredAt = CASE WHEN @markDelivered = 1 THEN @now ELSE DeliveredAt END,
                PaymentStatus = CASE WHEN @markPaidAsCod = 1 THEN 2 ELSE PaymentStatus END
            WHERE Id = @orderId
            """, new { orderId, status = (int)status, markDelivered, markPaidAsCod, now = DateTime.UtcNow }, tx);

        await conn.ExecuteAsync(
            """
            INSERT INTO dbo.OrderStatusHistories (OrderId, Status, Note, ChangedByUserId, ChangedAt)
            VALUES (@orderId, @status, @note, @actorId, @now)
            """, new { orderId, status = (int)status, note, actorId, now = DateTime.UtcNow }, tx);

        tx.Commit();
    }

    public async Task RestockAsync(
        IReadOnlyList<StockChange> changes, string reference, int actorId, CancellationToken ct = default)
    {
        if (changes.Count == 0) return;

        using var conn = factory.Create();
        conn.Open();
        using var tx = conn.BeginTransaction();

        foreach (var change in changes)
        {
            await conn.ExecuteAsync(
                "UPDATE dbo.ProductVariants SET StockQuantity = StockQuantity + @quantity WHERE Id = @variantId",
                new { variantId = change.VariantId, quantity = change.Quantity }, tx);

            var balance = await conn.ExecuteScalarAsync<int>(
                "SELECT StockQuantity FROM dbo.ProductVariants WHERE Id = @variantId",
                new { variantId = change.VariantId }, tx);

            await conn.ExecuteAsync(
                """
                INSERT INTO dbo.StockTransactions
                    (ProductVariantId, Type, Quantity, BalanceAfter, Reference, Reason, UserId, CreatedAt)
                VALUES (@variantId, 4, @quantity, @balance, @reference, 'Order cancelled', @actorId, @now)
                """,
                new
                {
                    variantId = change.VariantId,
                    quantity = change.Quantity,
                    balance,
                    reference,
                    actorId,
                    now = DateTime.UtcNow
                }, tx);
        }

        tx.Commit();
    }

    public async Task SetCancelledAsync(int orderId, string reason, bool refund, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        conn.Open();
        using var tx = conn.BeginTransaction();

        await conn.ExecuteAsync(
            """
            UPDATE dbo.SalesOrders
            SET Status = 7, CancelledAt = @now, CancellationReason = @reason,
                PaymentStatus = CASE WHEN @refund = 1 AND PaymentStatus = 2 THEN 4 ELSE PaymentStatus END
            WHERE Id = @orderId
            """, new { orderId, reason, refund, now = DateTime.UtcNow }, tx);

        await conn.ExecuteAsync(
            """
            INSERT INTO dbo.OrderStatusHistories (OrderId, Status, Note, ChangedByUserId, ChangedAt)
            VALUES (@orderId, 7, @reason, NULL, @now)
            """, new { orderId, reason, now = DateTime.UtcNow }, tx);

        tx.Commit();
    }

    public async Task<Delivery?> GetDeliveryAsync(int orderId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<Delivery>(
            """
            SELECT d.Id, d.OrderId, d.DeliveryZoneId, d.AssigneeName, d.AssigneePhone, d.TrackingReference,
                   d.Status, d.DispatchedAt, d.DeliveredAt, d.Notes, z.Name AS ZoneName
            FROM dbo.Deliveries d
            LEFT JOIN dbo.DeliveryZones z ON z.Id = d.DeliveryZoneId
            WHERE d.OrderId = @orderId
            """, new { orderId });
    }

    public async Task<IReadOnlyList<Delivery>> ListDeliveriesAsync(CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<Delivery>(
            """
            SELECT Id, OrderId, DeliveryZoneId, AssigneeName, AssigneePhone, TrackingReference,
                   Status, DispatchedAt, DeliveredAt, Notes
            FROM dbo.Deliveries
            """)).ToList();
    }

    public async Task UpsertDeliveryAsync(
        int orderId, DeliveryStatus status, string? assigneeName, string? assigneePhone,
        string? trackingReference, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        conn.Open();
        using var tx = conn.BeginTransaction();

        var deliveryId = await conn.ExecuteScalarAsync<int>(
            """
            IF EXISTS (SELECT 1 FROM dbo.Deliveries WHERE OrderId = @orderId)
            BEGIN
                UPDATE dbo.Deliveries
                SET Status = @status,
                    AssigneeName = COALESCE(@assigneeName, AssigneeName),
                    AssigneePhone = COALESCE(@assigneePhone, AssigneePhone),
                    TrackingReference = COALESCE(@trackingReference, TrackingReference),
                    DispatchedAt = CASE WHEN @status IN (3,4) AND DispatchedAt IS NULL THEN @now ELSE DispatchedAt END,
                    DeliveredAt = CASE WHEN @status = 4 THEN @now ELSE DeliveredAt END
                WHERE OrderId = @orderId;
                SELECT Id FROM dbo.Deliveries WHERE OrderId = @orderId;
            END
            ELSE
            BEGIN
                INSERT INTO dbo.Deliveries
                    (OrderId, Status, AssigneeName, AssigneePhone, TrackingReference, DispatchedAt, DeliveredAt)
                VALUES (@orderId, @status, @assigneeName, @assigneePhone, @trackingReference,
                        CASE WHEN @status IN (3,4) THEN @now ELSE NULL END,
                        CASE WHEN @status = 4 THEN @now ELSE NULL END);
                SELECT CAST(SCOPE_IDENTITY() AS INT);
            END
            """,
            new { orderId, status = (int)status, assigneeName, assigneePhone, trackingReference, now = DateTime.UtcNow },
            tx);

        await conn.ExecuteAsync(
            """
            INSERT INTO dbo.DeliveryStatusHistories (DeliveryId, Status, Note, ChangedAt)
            VALUES (@deliveryId, @status, @note, @now)
            """,
            new
            {
                deliveryId,
                status = (int)status,
                note = $"Delivery updated{(string.IsNullOrWhiteSpace(trackingReference) ? string.Empty : $" · {trackingReference.Trim()}")}",
                now = DateTime.UtcNow
            }, tx);

        tx.Commit();
    }

    public async Task<IReadOnlyList<DispatchRow>> GetDispatchAsync(CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<DispatchRow>(
            """
            SELECT o.Id AS OrderId, o.OrderNumber, u.FullName AS CustomerName, o.Pincode,
                   o.Status AS OrderStatus, o.PlacedAt, o.GrandTotal,
                   d.Id AS DeliveryId, d.AssigneeName, d.TrackingReference, d.Status AS DeliveryStatus
            FROM dbo.SalesOrders o
            INNER JOIN dbo.Users u ON u.Id = o.UserId
            LEFT JOIN dbo.Deliveries d ON d.OrderId = o.Id
            WHERE o.Status IN (2,3,4,5)
            ORDER BY o.PlacedAt
            """)).ToList();
    }

    public async Task<IReadOnlyList<SalesOrder>> GetOrdersForExportAsync(
        DateTime start, DateTime end, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<SalesOrder>(
            OrderSelect + " WHERE o.PlacedAt >= @start AND o.PlacedAt < @end ORDER BY o.PlacedAt",
            new { start, end })).ToList();
    }

    public async Task<Payment?> GetPaymentByGatewayOrderAsync(string gatewayOrderId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QueryFirstOrDefaultAsync<Payment>(
            "SELECT * FROM dbo.Payments WHERE GatewayOrderId = @gatewayOrderId ORDER BY Id DESC",
            new { gatewayOrderId });
    }

    public async Task<int> CreatePaymentAsync(Payment payment, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            """
            INSERT INTO dbo.Payments
                (OrderId, Method, Status, Amount, GatewayOrderId, GatewayPaymentId, FailureReason, GatewayResponse, CreatedAt, PaidAt)
            VALUES (@OrderId, @Method, @Status, @Amount, @GatewayOrderId, @GatewayPaymentId, @FailureReason,
                    @GatewayResponse, @CreatedAt, @PaidAt);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """, new
        {
            payment.OrderId,
            Method = (int)payment.Method,
            Status = (int)payment.Status,
            payment.Amount,
            payment.GatewayOrderId,
            payment.GatewayPaymentId,
            payment.FailureReason,
            payment.GatewayResponse,
            CreatedAt = payment.CreatedAt == default ? DateTime.UtcNow : payment.CreatedAt,
            payment.PaidAt
        });
    }

    public async Task UpdatePaymentAsync(Payment payment, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync(
            """
            UPDATE dbo.Payments
            SET Method = @Method, Status = @Status, Amount = @Amount, GatewayOrderId = @GatewayOrderId,
                GatewayPaymentId = @GatewayPaymentId, FailureReason = @FailureReason,
                GatewayResponse = @GatewayResponse, PaidAt = @PaidAt
            WHERE Id = @Id
            """, new
        {
            payment.Id,
            Method = (int)payment.Method,
            Status = (int)payment.Status,
            payment.Amount,
            payment.GatewayOrderId,
            payment.GatewayPaymentId,
            payment.FailureReason,
            payment.GatewayResponse,
            payment.PaidAt
        });
    }

    public async Task SettlePaymentAsync(
        int paymentId, int orderId, int newOrderStatus, int paymentStatus, string? historyNote,
        CancellationToken ct = default)
    {
        using var conn = factory.Create();
        conn.Open();
        using var tx = conn.BeginTransaction();

        var status = await conn.ExecuteScalarAsync<int>(
            """
            UPDATE dbo.SalesOrders
            SET PaymentStatus = @paymentStatus,
                Status = CASE WHEN @newOrderStatus > 0 THEN @newOrderStatus ELSE Status END
            OUTPUT INSERTED.Status
            WHERE Id = @orderId
            """, new { paymentStatus, newOrderStatus, orderId }, tx);

        await conn.ExecuteAsync("UPDATE dbo.Payments SET Status = @paymentStatus WHERE Id = @paymentId",
            new { paymentStatus, paymentId }, tx);

        if (!string.IsNullOrWhiteSpace(historyNote))
        {
            await conn.ExecuteAsync(
                """
                INSERT INTO dbo.OrderStatusHistories (OrderId, Status, Note, ChangedAt)
                VALUES (@orderId, @status, @historyNote, @now)
                """, new { orderId, status, historyNote, now = DateTime.UtcNow }, tx);
        }

        tx.Commit();
    }
}
