using Dapper;
using GktNaturals.Api.DAL.Models;
using GktNaturals.Api.Domain;

namespace GktNaturals.Api.DAL.Repositories;

public sealed class CatalogRepository(IDbConnectionFactory factory) : ICatalogRepository
{
    private const string VariantSelect = """
        SELECT Id, ProductId, Sku, Size, Volume, Unit, Mrp, SalePrice, StockQuantity, ReservedQuantity,
               StockQuantity - ReservedQuantity AS AvailableStock, ReorderLevel, IsActive
        FROM dbo.ProductVariants
        """;

    private const string ProductHeaderSelect = """
        SELECT p.Id, p.Name, p.Slug, p.CategoryId, c.Name AS CategoryName, c.Slug AS CategorySlug,
               p.ShortDescription, p.Description, p.Ingredients, p.UsageStorage, p.IsActive, p.IsFeatured, p.CreatedAt,
               (SELECT CAST(AVG(CAST(r.Rating AS DECIMAL(4,2))) AS DECIMAL(4,2))
                  FROM dbo.ProductReviews r WHERE r.ProductId = p.Id AND r.Status = 2) AS Rating,
               (SELECT COUNT(*) FROM dbo.ProductReviews r WHERE r.ProductId = p.Id AND r.Status = 2) AS ReviewCount
        FROM dbo.Products p
        INNER JOIN dbo.ProductCategories c ON c.Id = p.CategoryId
        """;

    private const string ComboItemSelect = """
        SELECT ci.Id, ci.ComboId, ci.ProductVariantId, ci.Quantity,
               pr.Name AS ProductName, v.Size, v.Sku,
               CASE WHEN v.SalePrice > 0 THEN v.SalePrice ELSE v.Mrp END AS Price,
               v.StockQuantity - v.ReservedQuantity AS AvailableStock
        FROM dbo.ComboItems ci
        INNER JOIN dbo.ProductVariants v ON v.Id = ci.ProductVariantId
        INNER JOIN dbo.Products pr ON pr.Id = v.ProductId
        """;

    // ---------------- Categories ----------------

    public async Task<IReadOnlyList<CategoryRow>> GetCategoriesAsync(bool activeOnly, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<CategoryRow>(
            """
            SELECT c.Id, c.Name, c.Slug, c.Description, c.ImageUrl, c.DisplayOrder, c.IsActive,
                   (SELECT COUNT(*) FROM dbo.Products p WHERE p.CategoryId = c.Id AND p.IsActive = 1) AS ProductCount
            FROM dbo.ProductCategories c
            WHERE (@activeOnly = 0 OR c.IsActive = 1)
            ORDER BY c.DisplayOrder, c.Name
            """, new { activeOnly })).ToList();
    }

    public async Task<CategoryRow?> GetCategoryBySlugAsync(string slug, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<CategoryRow>(
            """
            SELECT c.Id, c.Name, c.Slug, c.Description, c.ImageUrl, c.DisplayOrder, c.IsActive,
                   (SELECT COUNT(*) FROM dbo.Products p WHERE p.CategoryId = c.Id AND p.IsActive = 1) AS ProductCount
            FROM dbo.ProductCategories c
            WHERE c.Slug = @slug AND c.IsActive = 1
            """, new { slug });
    }

    public async Task<CategoryRow?> GetCategoryByIdAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<CategoryRow>(
            """
            SELECT c.Id, c.Name, c.Slug, c.Description, c.ImageUrl, c.DisplayOrder, c.IsActive,
                   (SELECT COUNT(*) FROM dbo.Products p WHERE p.CategoryId = c.Id) AS ProductCount
            FROM dbo.ProductCategories c
            WHERE c.Id = @id
            """, new { id });
    }

    public async Task<bool> CategorySlugExistsAsync(string slug, int? excludeId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.ProductCategories WHERE Slug = @slug AND (@excludeId IS NULL OR Id <> @excludeId)",
            new { slug, excludeId }) > 0;
    }

    public async Task<bool> CategoryExistsAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.ProductCategories WHERE Id = @id", new { id }) > 0;
    }

    public async Task<int> CountCategoryProductsAsync(int categoryId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.Products WHERE CategoryId = @categoryId", new { categoryId });
    }

    public async Task<int> CreateCategoryAsync(ProductCategory category, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            """
            INSERT INTO dbo.ProductCategories (Name, Slug, Description, ImageUrl, DisplayOrder, IsActive)
            VALUES (@Name, @Slug, @Description, @ImageUrl, @DisplayOrder, @IsActive);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """, category);
    }

    public async Task UpdateCategoryAsync(ProductCategory category, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync(
            """
            UPDATE dbo.ProductCategories
            SET Name = @Name, Slug = @Slug, Description = @Description, ImageUrl = @ImageUrl,
                DisplayOrder = @DisplayOrder, IsActive = @IsActive
            WHERE Id = @Id
            """, category);
    }

    public async Task DeleteCategoryAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync("DELETE FROM dbo.ProductCategories WHERE Id = @id", new { id });
    }

    // ---------------- Products ----------------

    public async Task<PagedRows<ProductCardRow>> SearchProductsAsync(
        string? category, string? search, string? size, decimal? minPrice, decimal? maxPrice,
        bool? inStock, string? sort, int page, int pageSize, CancellationToken ct = default)
    {
        var orderBy = sort switch
        {
            "price-asc" => "MinPrice, Id",
            "price-desc" => "MinPrice DESC, Id",
            "newest" => "CreatedAt DESC",
            "name" => "Name",
            _ => "IsFeatured DESC, Id"
        };

        using var conn = factory.Create();
        var rows = (await conn.QueryAsync<ProductSearchRow>(
            $"""
            ;WITH Filtered AS (
                SELECT p.Id, p.Name, p.Slug, c.Name AS CategoryName, c.Slug AS CategorySlug, p.IsFeatured, p.CreatedAt,
                       (SELECT TOP 1 i.Url FROM dbo.ProductImages i
                         WHERE i.ProductId = p.Id ORDER BY i.IsPrimary DESC, i.DisplayOrder) AS ImageUrl,
                       (SELECT CAST(AVG(CAST(r.Rating AS DECIMAL(4,2))) AS DECIMAL(4,2))
                          FROM dbo.ProductReviews r WHERE r.ProductId = p.Id AND r.Status = 2) AS Rating,
                       (SELECT COUNT(*) FROM dbo.ProductReviews r WHERE r.ProductId = p.Id AND r.Status = 2) AS ReviewCount,
                       (SELECT MIN(CASE WHEN v.SalePrice > 0 THEN v.SalePrice ELSE v.Mrp END)
                          FROM dbo.ProductVariants v WHERE v.ProductId = p.Id AND v.IsActive = 1) AS MinPrice
                FROM dbo.Products p
                INNER JOIN dbo.ProductCategories c ON c.Id = p.CategoryId
                WHERE p.IsActive = 1 AND c.IsActive = 1
                  AND (@category IS NULL OR c.Slug = @category)
                  AND (@search IS NULL OR p.Name LIKE @pattern OR p.ShortDescription LIKE @pattern OR c.Name LIKE @pattern)
                  AND (@size IS NULL OR EXISTS (SELECT 1 FROM dbo.ProductVariants v
                        WHERE v.ProductId = p.Id AND v.IsActive = 1 AND v.Size = @size))
                  AND (@minPrice IS NULL OR EXISTS (SELECT 1 FROM dbo.ProductVariants v
                        WHERE v.ProductId = p.Id AND v.IsActive = 1
                          AND (CASE WHEN v.SalePrice > 0 THEN v.SalePrice ELSE v.Mrp END) >= @minPrice))
                  AND (@maxPrice IS NULL OR EXISTS (SELECT 1 FROM dbo.ProductVariants v
                        WHERE v.ProductId = p.Id AND v.IsActive = 1
                          AND (CASE WHEN v.SalePrice > 0 THEN v.SalePrice ELSE v.Mrp END) <= @maxPrice))
                  AND (@inStock IS NULL OR @inStock = 0 OR EXISTS (SELECT 1 FROM dbo.ProductVariants v
                        WHERE v.ProductId = p.Id AND v.IsActive = 1 AND v.StockQuantity - v.ReservedQuantity > 0))
            )
            SELECT Id, Name, Slug, CategoryName, CategorySlug, ImageUrl, Rating, ReviewCount, IsFeatured, MinPrice,
                   COUNT(*) OVER() AS Total
            FROM Filtered
            ORDER BY {orderBy}
            OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY
            """,
            new
            {
                category,
                search,
                pattern = $"%{search}%",
                size,
                minPrice,
                maxPrice,
                inStock,
                offset = (page - 1) * pageSize,
                pageSize
            })).ToList();

        var total = rows.FirstOrDefault()?.Total ?? 0;
        return new PagedRows<ProductCardRow>(
            rows.Select(r => new ProductCardRow(r.Id, r.Name, r.Slug, r.CategoryName, r.CategorySlug, r.ImageUrl,
                r.Rating, r.ReviewCount, r.IsFeatured)).ToList(),
            total);
    }

    public async Task<ProductHeaderRow?> GetProductBySlugAsync(string slug, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<ProductHeaderRow>(
            ProductHeaderSelect + " WHERE p.Slug = @slug AND p.IsActive = 1", new { slug });
    }

    public async Task<ProductHeaderRow?> GetProductByIdAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<ProductHeaderRow>(
            ProductHeaderSelect + " WHERE p.Id = @id", new { id });
    }

    public async Task<PagedRows<AdminProductRow>> ListAdminProductsAsync(
        string? search, int? categoryId, bool? active, int page, int pageSize, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        var rows = (await conn.QueryAsync<AdminProductRow>(
            """
            SELECT p.Id, p.Name, p.Slug, c.Name AS CategoryName,
                   (SELECT TOP 1 i.Url FROM dbo.ProductImages i
                     WHERE i.ProductId = p.Id ORDER BY i.IsPrimary DESC, i.DisplayOrder) AS ImageUrl,
                   (SELECT COUNT(*) FROM dbo.ProductVariants v WHERE v.ProductId = p.Id AND v.IsActive = 1) AS VariantCount,
                   ISNULL((SELECT MIN(CASE WHEN v.SalePrice > 0 THEN v.SalePrice ELSE v.Mrp END)
                     FROM dbo.ProductVariants v WHERE v.ProductId = p.Id AND v.IsActive = 1), 0) AS MinPrice,
                   ISNULL((SELECT SUM(v.StockQuantity) FROM dbo.ProductVariants v WHERE v.ProductId = p.Id), 0) AS TotalStock,
                   p.IsActive, p.IsFeatured, COUNT(*) OVER() AS Total
            FROM dbo.Products p
            INNER JOIN dbo.ProductCategories c ON c.Id = p.CategoryId
            WHERE (@search IS NULL OR p.Name LIKE @pattern OR c.Name LIKE @pattern
                   OR EXISTS (SELECT 1 FROM dbo.ProductVariants v WHERE v.ProductId = p.Id AND v.Sku LIKE @pattern))
              AND (@categoryId IS NULL OR p.CategoryId = @categoryId)
              AND (@active IS NULL OR p.IsActive = @active)
            ORDER BY c.Name, p.Name
            OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY
            """,
            new { search, pattern = $"%{search}%", categoryId, active, offset = (page - 1) * pageSize, pageSize }))
            .ToList();

        return new PagedRows<AdminProductRow>(rows, rows.FirstOrDefault()?.Total ?? 0);
    }

    public async Task<IReadOnlyList<VariantRow>> GetVariantsAsync(int productId, bool activeOnly, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<VariantRow>(
            VariantSelect + " WHERE ProductId = @productId AND (@activeOnly = 0 OR IsActive = 1) ORDER BY Volume",
            new { productId, activeOnly })).ToList();
    }

    public async Task<VariantRow?> GetVariantByIdAsync(int variantId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<VariantRow>(VariantSelect + " WHERE Id = @variantId",
            new { variantId });
    }

    public async Task<IReadOnlyList<VariantRow>> GetVariantsForProductsAsync(
        IReadOnlyCollection<int> productIds, CancellationToken ct = default)
    {
        if (productIds.Count == 0) return [];
        using var conn = factory.Create();
        return (await conn.QueryAsync<VariantRow>(
            VariantSelect + " WHERE ProductId IN @productIds AND IsActive = 1 ORDER BY Volume",
            new { productIds })).ToList();
    }

    public async Task<IReadOnlyList<ImageRow>> GetImagesAsync(
        IReadOnlyCollection<int> productIds, CancellationToken ct = default)
    {
        if (productIds.Count == 0) return [];
        using var conn = factory.Create();
        return (await conn.QueryAsync<ImageRow>(
            """
            SELECT Id, ProductId, Url, AltText, DisplayOrder, IsPrimary
            FROM dbo.ProductImages WHERE ProductId IN @productIds
            ORDER BY IsPrimary DESC, DisplayOrder
            """, new { productIds })).ToList();
    }

    public async Task<int> CreateProductAsync(
        Product product, IReadOnlyList<ProductVariant> variants, IReadOnlyList<ProductImage> images,
        CancellationToken ct = default)
    {
        using var conn = factory.Create();
        conn.Open();
        using var tx = conn.BeginTransaction();

        var productId = await conn.ExecuteScalarAsync<int>(
            """
            INSERT INTO dbo.Products
                (Name, Slug, CategoryId, ShortDescription, Description, Ingredients, UsageStorage, IsActive, IsFeatured, CreatedAt)
            VALUES (@Name, @Slug, @CategoryId, @ShortDescription, @Description, @Ingredients, @UsageStorage, @IsActive, @IsFeatured, @CreatedAt);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """, product, tx);

        foreach (var variant in variants)
        {
            await conn.ExecuteAsync(
                """
                INSERT INTO dbo.ProductVariants
                    (ProductId, Sku, Size, Volume, Unit, Mrp, SalePrice, StockQuantity, ReservedQuantity, ReorderLevel, IsActive)
                VALUES (@productId, @Sku, @Size, @Volume, @Unit, @Mrp, @SalePrice, @StockQuantity, 0, @ReorderLevel, @IsActive)
                """,
                new
                {
                    productId, variant.Sku, variant.Size, variant.Volume, variant.Unit,
                    variant.Mrp, variant.SalePrice, variant.StockQuantity, variant.ReorderLevel, variant.IsActive
                }, tx);
        }

        foreach (var image in images)
        {
            await conn.ExecuteAsync(
                """
                INSERT INTO dbo.ProductImages (ProductId, Url, AltText, DisplayOrder, IsPrimary)
                VALUES (@productId, @Url, @AltText, @DisplayOrder, @IsPrimary)
                """, new { productId, image.Url, image.AltText, image.DisplayOrder, image.IsPrimary }, tx);
        }

        tx.Commit();
        return productId;
    }

    public async Task UpdateProductAsync(
        Product product, IReadOnlyList<ProductVariant> upserts, IReadOnlyList<ProductImage> images,
        CancellationToken ct = default)
    {
        using var conn = factory.Create();
        conn.Open();
        using var tx = conn.BeginTransaction();

        await conn.ExecuteAsync(
            """
            UPDATE dbo.Products
            SET Name = @Name, Slug = @Slug, CategoryId = @CategoryId, ShortDescription = @ShortDescription,
                Description = @Description, Ingredients = @Ingredients, UsageStorage = @UsageStorage,
                IsActive = @IsActive, IsFeatured = @IsFeatured
            WHERE Id = @Id
            """, product, tx);

        foreach (var variant in upserts)
        {
            if (variant.Id > 0)
            {
                await conn.ExecuteAsync(
                    """
                    UPDATE dbo.ProductVariants
                    SET Sku = @Sku, Size = @Size, Volume = @Volume, Unit = @Unit, Mrp = @Mrp, SalePrice = @SalePrice,
                        StockQuantity = @StockQuantity, ReorderLevel = @ReorderLevel, IsActive = @IsActive
                    WHERE Id = @Id AND ProductId = @productId
                    """, new
                {
                    variant.Id, variant.Sku, variant.Size, variant.Volume, variant.Unit, variant.Mrp,
                    variant.SalePrice, variant.StockQuantity, variant.ReorderLevel, variant.IsActive,
                    productId = product.Id
                }, tx);
            }
            else
            {
                await conn.ExecuteAsync(
                    """
                    INSERT INTO dbo.ProductVariants
                        (ProductId, Sku, Size, Volume, Unit, Mrp, SalePrice, StockQuantity, ReservedQuantity, ReorderLevel, IsActive)
                    VALUES (@productId, @Sku, @Size, @Volume, @Unit, @Mrp, @SalePrice, @StockQuantity, 0, @ReorderLevel, @IsActive)
                    """, new
                {
                    productId = product.Id, variant.Sku, variant.Size, variant.Volume, variant.Unit,
                    variant.Mrp, variant.SalePrice, variant.StockQuantity, variant.ReorderLevel, variant.IsActive
                }, tx);
            }
        }

        await conn.ExecuteAsync("DELETE FROM dbo.ProductImages WHERE ProductId = @productId",
            new { productId = product.Id }, tx);

        foreach (var image in images)
        {
            await conn.ExecuteAsync(
                """
                INSERT INTO dbo.ProductImages (ProductId, Url, AltText, DisplayOrder, IsPrimary)
                VALUES (@productId, @Url, @AltText, @DisplayOrder, @IsPrimary)
                """, new { productId = product.Id, image.Url, image.AltText, image.DisplayOrder, image.IsPrimary }, tx);
        }

        tx.Commit();
    }

    public async Task<IReadOnlyList<int>> RemoveVariantsAsync(
        int productId, IReadOnlyCollection<int> keepVariantIds, CancellationToken ct = default)
    {
        var keep = keepVariantIds.Count == 0 ? [0] : keepVariantIds.ToArray();

        using var conn = factory.Create();
        conn.Open();
        using var tx = conn.BeginTransaction();

        await conn.ExecuteAsync(
            """
            UPDATE v SET IsActive = 0
            FROM dbo.ProductVariants v
            WHERE v.ProductId = @productId AND v.Id NOT IN @keep
              AND (EXISTS (SELECT 1 FROM dbo.SalesOrderItems i WHERE i.ProductVariantId = v.Id)
                   OR EXISTS (SELECT 1 FROM dbo.ComboItems ci WHERE ci.ProductVariantId = v.Id))
            """, new { productId, keep }, tx);

        var removed = (await conn.QueryAsync<int>(
            """
            SELECT Id FROM dbo.ProductVariants v
            WHERE v.ProductId = @productId AND v.Id NOT IN @keep
              AND NOT EXISTS (SELECT 1 FROM dbo.SalesOrderItems i WHERE i.ProductVariantId = v.Id)
              AND NOT EXISTS (SELECT 1 FROM dbo.ComboItems ci WHERE ci.ProductVariantId = v.Id)
            """, new { productId, keep }, tx)).ToList();

        if (removed.Count > 0)
        {
            await conn.ExecuteAsync("DELETE FROM dbo.ProductVariants WHERE Id IN @removed",
                new { removed }, tx);
        }

        tx.Commit();
        return removed;
    }

    public async Task DeactivateProductAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync("UPDATE dbo.Products SET IsActive = 0 WHERE Id = @id", new { id });
    }

    public async Task<bool> ProductSlugExistsAsync(string slug, int? excludeId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.Products WHERE Slug = @slug AND (@excludeId IS NULL OR Id <> @excludeId)",
            new { slug, excludeId }) > 0;
    }

    public async Task<bool> SkuExistsAsync(string sku, int? excludeVariantId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.ProductVariants WHERE Sku = @sku AND (@excludeVariantId IS NULL OR Id <> @excludeVariantId)",
            new { sku, excludeVariantId }) > 0;
    }

    public async Task<bool> ProductExistsAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.Products WHERE Id = @id AND IsActive = 1", new { id }) > 0;
    }

    public async Task<bool> VariantExistsAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.ProductVariants WHERE Id = @id", new { id }) > 0;
    }

    public async Task<int> CountVariantsAsync(IReadOnlyCollection<int> variantIds, CancellationToken ct = default)
    {
        if (variantIds.Count == 0) return 0;
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.ProductVariants WHERE Id IN @variantIds", new { variantIds });
    }

    public async Task<bool> VariantReferencedAsync(int variantId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.SalesOrderItems WHERE ProductVariantId = @variantId", new { variantId }) > 0;
    }

    // ---------------- Reviews ----------------

    public async Task<IReadOnlyList<ProductReview>> GetApprovedReviewsAsync(int productId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<ProductReview>(
            """
            SELECT r.Id, r.ProductId, r.UserId, r.OrderId, r.Rating, r.Comment, r.Status, r.CreatedAt,
                   u.FullName AS CustomerName
            FROM dbo.ProductReviews r
            INNER JOIN dbo.Users u ON u.Id = r.UserId
            WHERE r.ProductId = @productId AND r.Status = 2
            ORDER BY r.CreatedAt DESC
            """, new { productId })).ToList();
    }

    public async Task<bool> ReviewExistsAsync(int productId, int userId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.ProductReviews WHERE ProductId = @productId AND UserId = @userId",
            new { productId, userId }) > 0;
    }

    public async Task<int?> GetDeliveredOrderForProductAsync(int userId, int productId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int?>(
            """
            SELECT TOP 1 o.Id
            FROM dbo.SalesOrders o
            INNER JOIN dbo.SalesOrderItems i ON i.OrderId = o.Id
            INNER JOIN dbo.ProductVariants v ON v.Id = i.ProductVariantId
            WHERE o.UserId = @userId AND o.Status = 6 AND v.ProductId = @productId
            ORDER BY o.PlacedAt DESC
            """, new { userId, productId });
    }

    public async Task CreateReviewAsync(ProductReview review, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync(
            """
            INSERT INTO dbo.ProductReviews (ProductId, UserId, OrderId, Rating, Comment, Status, CreatedAt)
            VALUES (@ProductId, @UserId, @OrderId, @Rating, @Comment, @Status, @CreatedAt)
            """, new
        {
            review.ProductId,
            review.UserId,
            review.OrderId,
            review.Rating,
            review.Comment,
            Status = (int)review.Status,
            CreatedAt = review.CreatedAt == default ? DateTime.UtcNow : review.CreatedAt
        });
    }

    public async Task<IReadOnlyList<ReviewRow>> ListReviewsAsync(int? status, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<ReviewRow>(
            """
            SELECT r.Id, r.ProductId, p.Name AS ProductName, p.Slug AS ProductSlug, u.FullName AS CustomerName,
                   r.Rating, r.Comment, r.CreatedAt, r.Status
            FROM dbo.ProductReviews r
            INNER JOIN dbo.Products p ON p.Id = r.ProductId
            INNER JOIN dbo.Users u ON u.Id = r.UserId
            WHERE (@status IS NULL OR r.Status = @status)
            ORDER BY r.CreatedAt DESC
            """, new { status })).ToList();
    }

    public async Task<bool> SetReviewStatusAsync(int id, int status, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteAsync("UPDATE dbo.ProductReviews SET Status = @status WHERE Id = @id",
            new { id, status }) > 0;
    }

    public async Task<bool> IsWishlistedAsync(int userId, int productId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.WishlistItems WHERE UserId = @userId AND ProductId = @productId",
            new { userId, productId }) > 0;
    }

    // ---------------- Combos ----------------

    public async Task<IReadOnlyList<ComboRow>> GetCombosAsync(
        bool activeOnly, bool activeWindowOnly, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<ComboRow>(
            """
            SELECT Id, Name, Slug, Description, ImageUrl, ComboPrice, StartsAt, EndsAt, IsActive
            FROM dbo.Combos
            WHERE (@activeOnly = 0 OR IsActive = 1)
              AND (@activeWindowOnly = 0 OR ((StartsAt IS NULL OR StartsAt <= @now) AND (EndsAt IS NULL OR EndsAt >= @now)))
            ORDER BY Id
            """, new { activeOnly, activeWindowOnly, now = DateTime.UtcNow })).ToList();
    }

    public async Task<ComboRow?> GetComboByIdAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<ComboRow>(
            """
            SELECT Id, Name, Slug, Description, ImageUrl, ComboPrice, StartsAt, EndsAt, IsActive
            FROM dbo.Combos WHERE Id = @id
            """, new { id });
    }

    public async Task<IReadOnlyList<ComboItemRow>> GetComboItemsAsync(
        IReadOnlyCollection<int> comboIds, CancellationToken ct = default)
    {
        if (comboIds.Count == 0) return [];
        using var conn = factory.Create();
        return (await conn.QueryAsync<ComboItemRow>(
            ComboItemSelect + " WHERE ci.ComboId IN @comboIds ORDER BY ci.Id", new { comboIds })).ToList();
    }

    public async Task<ComboItemRow?> GetComboForCartAsync(int comboId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<ComboItemRow>(
            ComboItemSelect + " WHERE ci.ComboId = @comboId", new { comboId });
    }

    public async Task<bool> ComboSlugExistsAsync(string slug, int? excludeId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.Combos WHERE Slug = @slug AND (@excludeId IS NULL OR Id <> @excludeId)",
            new { slug, excludeId }) > 0;
    }

    public async Task<int> CreateComboAsync(Combo combo, IReadOnlyList<ComboItem> items, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        conn.Open();
        using var tx = conn.BeginTransaction();

        var comboId = await conn.ExecuteScalarAsync<int>(
            """
            INSERT INTO dbo.Combos (Name, Slug, Description, ImageUrl, ComboPrice, StartsAt, EndsAt, IsActive)
            VALUES (@Name, @Slug, @Description, @ImageUrl, @ComboPrice, @StartsAt, @EndsAt, @IsActive);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """, combo, tx);

        foreach (var item in items)
        {
            await conn.ExecuteAsync(
                "INSERT INTO dbo.ComboItems (ComboId, ProductVariantId, Quantity) VALUES (@comboId, @variantId, @quantity)",
                new { comboId, variantId = item.ProductVariantId, quantity = item.Quantity }, tx);
        }

        tx.Commit();
        return comboId;
    }

    public async Task UpdateComboAsync(Combo combo, IReadOnlyList<ComboItem> items, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        conn.Open();
        using var tx = conn.BeginTransaction();

        await conn.ExecuteAsync(
            """
            UPDATE dbo.Combos
            SET Name = @Name, Slug = @Slug, Description = @Description, ImageUrl = @ImageUrl,
                ComboPrice = @ComboPrice, StartsAt = @StartsAt, EndsAt = @EndsAt, IsActive = @IsActive
            WHERE Id = @Id
            """, combo, tx);
        await conn.ExecuteAsync("DELETE FROM dbo.ComboItems WHERE ComboId = @Id", new { combo.Id }, tx);

        foreach (var item in items)
        {
            await conn.ExecuteAsync(
                "INSERT INTO dbo.ComboItems (ComboId, ProductVariantId, Quantity) VALUES (@comboId, @variantId, @quantity)",
                new { comboId = combo.Id, variantId = item.ProductVariantId, quantity = item.Quantity }, tx);
        }

        tx.Commit();
    }

    public async Task DeactivateComboAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync("UPDATE dbo.Combos SET IsActive = 0 WHERE Id = @id", new { id });
    }

    // ---------------- Banners ----------------

    public async Task<IReadOnlyList<Banner>> GetBannersAsync(
        bool activeOnly, bool activeWindowOnly, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<Banner>(
            """
            SELECT * FROM dbo.Banners
            WHERE (@activeOnly = 0 OR IsActive = 1)
              AND (@activeWindowOnly = 0 OR ((StartsAt IS NULL OR StartsAt <= @now) AND (EndsAt IS NULL OR EndsAt >= @now)))
            ORDER BY DisplayOrder
            """, new { activeOnly, activeWindowOnly, now = DateTime.UtcNow })).ToList();
    }

    public async Task<int> CreateBannerAsync(Banner banner, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            """
            INSERT INTO dbo.Banners
                (Title, Subtitle, DesktopImageUrl, MobileImageUrl, CtaLabel, CtaUrl, DisplayOrder, StartsAt, EndsAt, IsActive)
            VALUES (@Title, @Subtitle, @DesktopImageUrl, @MobileImageUrl, @CtaLabel, @CtaUrl, @DisplayOrder, @StartsAt, @EndsAt, @IsActive);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """, banner);
    }

    public async Task<bool> UpdateBannerAsync(Banner banner, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteAsync(
            """
            UPDATE dbo.Banners
            SET Title = @Title, Subtitle = @Subtitle, DesktopImageUrl = @DesktopImageUrl, MobileImageUrl = @MobileImageUrl,
                CtaLabel = @CtaLabel, CtaUrl = @CtaUrl, DisplayOrder = @DisplayOrder,
                StartsAt = @StartsAt, EndsAt = @EndsAt, IsActive = @IsActive
            WHERE Id = @Id
            """, banner) > 0;
    }

    public async Task<bool> DeleteBannerAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteAsync("DELETE FROM dbo.Banners WHERE Id = @id", new { id }) > 0;
    }

    // ---------------- Static pages ----------------

    public async Task<IReadOnlyList<PageRow>> GetPagesAsync(CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<PageRow>(
            "SELECT Id, Slug, Title, BodyHtml, IsPublished, UpdatedAt FROM dbo.StaticPages ORDER BY Slug")).ToList();
    }

    public async Task<PageRow?> GetPageByIdAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<PageRow>(
            "SELECT Id, Slug, Title, BodyHtml, IsPublished, UpdatedAt FROM dbo.StaticPages WHERE Id = @id",
            new { id });
    }

    public async Task<PageRow?> GetPageBySlugAsync(string slug, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<PageRow>(
            "SELECT Id, Slug, Title, BodyHtml, IsPublished, UpdatedAt FROM dbo.StaticPages WHERE Slug = @slug AND IsPublished = 1",
            new { slug });
    }

    public async Task<bool> PageSlugExistsAsync(string slug, int? excludeId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.StaticPages WHERE Slug = @slug AND (@excludeId IS NULL OR Id <> @excludeId)",
            new { slug, excludeId }) > 0;
    }

    public async Task<int> CreatePageAsync(StaticPage page, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            """
            INSERT INTO dbo.StaticPages (Slug, Title, BodyHtml, IsPublished, UpdatedAt)
            VALUES (@Slug, @Title, @BodyHtml, @IsPublished, @UpdatedAt);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """, page);
    }

    public async Task<bool> UpdatePageAsync(StaticPage page, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteAsync(
            """
            UPDATE dbo.StaticPages
            SET Slug = @Slug, Title = @Title, BodyHtml = @BodyHtml, IsPublished = @IsPublished, UpdatedAt = @UpdatedAt
            WHERE Id = @Id
            """, page) > 0;
    }

    public async Task<bool> DeletePageAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteAsync("DELETE FROM dbo.StaticPages WHERE Id = @id", new { id }) > 0;
    }

    // ---------------- Enquiries ----------------

    public async Task<int> CreateEnquiryAsync(ContactEnquiry enquiry, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            """
            INSERT INTO dbo.ContactEnquiries (Name, Phone, Email, Message, Status, CreatedAt)
            VALUES (@Name, @Phone, @Email, @Message, @Status, @CreatedAt);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """, new
        {
            enquiry.Name,
            enquiry.Phone,
            enquiry.Email,
            enquiry.Message,
            Status = (int)enquiry.Status,
            CreatedAt = enquiry.CreatedAt == default ? DateTime.UtcNow : enquiry.CreatedAt
        });
    }

    public async Task<IReadOnlyList<EnquiryRow>> ListEnquiriesAsync(int? status, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<EnquiryRow>(
            """
            SELECT Id, Name, Phone, Email, Message, Status, CreatedAt FROM dbo.ContactEnquiries
            WHERE (@status IS NULL OR Status = @status)
            ORDER BY CreatedAt DESC
            """, new { status })).ToList();
    }

    public async Task<bool> SetEnquiryStatusAsync(int id, int status, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteAsync("UPDATE dbo.ContactEnquiries SET Status = @status WHERE Id = @id",
            new { id, status }) > 0;
    }

    // ---------------- Coupons ----------------

    public async Task<IReadOnlyList<Coupon>> GetCouponsAsync(CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<Coupon>("SELECT * FROM dbo.Coupons ORDER BY Id DESC")).ToList();
    }

    public async Task<Coupon?> GetCouponByCodeAsync(string code, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<Coupon>("SELECT * FROM dbo.Coupons WHERE Code = @code", new { code });
    }

    public async Task<Coupon?> GetCouponByIdAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QuerySingleOrDefaultAsync<Coupon>("SELECT * FROM dbo.Coupons WHERE Id = @id", new { id });
    }

    public async Task<bool> CouponCodeExistsAsync(string code, int? excludeId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.Coupons WHERE Code = @code AND (@excludeId IS NULL OR Id <> @excludeId)",
            new { code, excludeId }) > 0;
    }

    public async Task<int> CountCouponUsageAsync(int couponId, int? userId, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.CouponUsages WHERE CouponId = @couponId AND (@userId IS NULL OR UserId = @userId)",
            new { couponId, userId });
    }

    public async Task<int> CreateCouponAsync(Coupon coupon, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteScalarAsync<int>(
            """
            INSERT INTO dbo.Coupons
                (Code, Description, Type, Value, MinimumOrderAmount, MaxDiscountAmount, StartsAt, EndsAt,
                 UsageLimit, PerCustomerLimit, IsActive)
            VALUES (@Code, @Description, @Type, @Value, @MinimumOrderAmount, @MaxDiscountAmount, @StartsAt, @EndsAt,
                    @UsageLimit, @PerCustomerLimit, @IsActive);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """, new
        {
            coupon.Code,
            coupon.Description,
            Type = (int)coupon.Type,
            coupon.Value,
            coupon.MinimumOrderAmount,
            coupon.MaxDiscountAmount,
            coupon.StartsAt,
            coupon.EndsAt,
            coupon.UsageLimit,
            coupon.PerCustomerLimit,
            coupon.IsActive
        });
    }

    public async Task UpdateCouponAsync(Coupon coupon, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync(
            """
            UPDATE dbo.Coupons
            SET Code = @Code, Description = @Description, Type = @Type, Value = @Value,
                MinimumOrderAmount = @MinimumOrderAmount, MaxDiscountAmount = @MaxDiscountAmount,
                StartsAt = @StartsAt, EndsAt = @EndsAt, UsageLimit = @UsageLimit,
                PerCustomerLimit = @PerCustomerLimit, IsActive = @IsActive
            WHERE Id = @Id
            """, new
        {
            coupon.Id,
            coupon.Code,
            coupon.Description,
            Type = (int)coupon.Type,
            coupon.Value,
            coupon.MinimumOrderAmount,
            coupon.MaxDiscountAmount,
            coupon.StartsAt,
            coupon.EndsAt,
            coupon.UsageLimit,
            coupon.PerCustomerLimit,
            coupon.IsActive
        });
    }

    public async Task DeactivateCouponAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync("UPDATE dbo.Coupons SET IsActive = 0 WHERE Id = @id", new { id });
    }

    // ---------------- Delivery zones ----------------

    public async Task<ZoneRow?> ResolveZoneAsync(string pincode, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QueryFirstOrDefaultAsync<ZoneRow>(
            """
            SELECT z.Id, z.Name, z.DeliveryFee, z.FreeDeliveryThreshold, z.EstimatedDays, z.IsActive,
                   CAST(NULL AS NVARCHAR(MAX)) AS Pincodes
            FROM dbo.ServiceablePincodes sp
            INNER JOIN dbo.DeliveryZones z ON z.Id = sp.DeliveryZoneId
            WHERE sp.Pincode = @pincode AND z.IsActive = 1
            """, new { pincode });
    }

    public async Task<ZoneRow?> GetZoneByIdAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.QueryFirstOrDefaultAsync<ZoneRow>(
            """
            SELECT z.Id, z.Name, z.DeliveryFee, z.FreeDeliveryThreshold, z.EstimatedDays, z.IsActive,
                   (SELECT STRING_AGG(sp.Pincode, ',') WITHIN GROUP (ORDER BY sp.Pincode)
                      FROM dbo.ServiceablePincodes sp WHERE sp.DeliveryZoneId = z.Id) AS Pincodes
            FROM dbo.DeliveryZones z WHERE z.Id = @id
            """, new { id });
    }

    public async Task<IReadOnlyList<ZoneRow>> GetZonesAsync(CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return (await conn.QueryAsync<ZoneRow>(
            """
            SELECT z.Id, z.Name, z.DeliveryFee, z.FreeDeliveryThreshold, z.EstimatedDays, z.IsActive,
                   (SELECT STRING_AGG(sp.Pincode, ',') WITHIN GROUP (ORDER BY sp.Pincode)
                      FROM dbo.ServiceablePincodes sp WHERE sp.DeliveryZoneId = z.Id) AS Pincodes
            FROM dbo.DeliveryZones z
            ORDER BY z.Name
            """)).ToList();
    }

    public async Task<IReadOnlyList<string>> GetConflictingPincodesAsync(
        IReadOnlyCollection<string> pincodes, int? excludeZoneId, CancellationToken ct = default)
    {
        if (pincodes.Count == 0) return [];
        using var conn = factory.Create();
        return (await conn.QueryAsync<string>(
            """
            SELECT Pincode FROM dbo.ServiceablePincodes
            WHERE Pincode IN @pincodes AND (@excludeZoneId IS NULL OR DeliveryZoneId <> @excludeZoneId)
            """, new { pincodes, excludeZoneId })).ToList();
    }

    public async Task<int> CreateZoneAsync(DeliveryZone zone, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        conn.Open();
        using var tx = conn.BeginTransaction();

        var zoneId = await conn.ExecuteScalarAsync<int>(
            """
            INSERT INTO dbo.DeliveryZones (Name, DeliveryFee, FreeDeliveryThreshold, EstimatedDays, IsActive)
            VALUES (@Name, @DeliveryFee, @FreeDeliveryThreshold, @EstimatedDays, @IsActive);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """, zone, tx);

        foreach (var pincode in zone.Pincodes.Distinct())
        {
            await conn.ExecuteAsync(
                "INSERT INTO dbo.ServiceablePincodes (DeliveryZoneId, Pincode) VALUES (@zoneId, @pincode)",
                new { zoneId, pincode }, tx);
        }

        tx.Commit();
        return zoneId;
    }

    public async Task<bool> UpdateZoneAsync(DeliveryZone zone, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        conn.Open();
        using var tx = conn.BeginTransaction();

        var affected = await conn.ExecuteAsync(
            """
            UPDATE dbo.DeliveryZones
            SET Name = @Name, DeliveryFee = @DeliveryFee, FreeDeliveryThreshold = @FreeDeliveryThreshold,
                EstimatedDays = @EstimatedDays, IsActive = @IsActive
            WHERE Id = @Id
            """, zone, tx);

        await conn.ExecuteAsync("DELETE FROM dbo.ServiceablePincodes WHERE DeliveryZoneId = @Id", new { zone.Id }, tx);

        foreach (var pincode in zone.Pincodes.Distinct())
        {
            await conn.ExecuteAsync(
                "INSERT INTO dbo.ServiceablePincodes (DeliveryZoneId, Pincode) VALUES (@zoneId, @pincode)",
                new { zoneId = zone.Id, pincode }, tx);
        }

        tx.Commit();
        return affected > 0;
    }

    public async Task<bool> DeleteZoneAsync(int id, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        return await conn.ExecuteAsync("DELETE FROM dbo.DeliveryZones WHERE Id = @id", new { id }) > 0;
    }
}
