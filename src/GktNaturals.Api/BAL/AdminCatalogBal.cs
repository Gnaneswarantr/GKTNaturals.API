using GktNaturals.Api.BAL.Common;
using GktNaturals.Api.Contracts;
using GktNaturals.Api.DAL;
using GktNaturals.Api.DAL.Models;
using GktNaturals.Api.Domain;

namespace GktNaturals.Api.BAL;

public class AdminCatalogBal(ICatalogRepository catalog, IInventoryRepository inventory)
{
    // ---------------- Categories ----------------

    public async Task<CategoryDto[]> CategoriesAsync(CancellationToken ct = default)
    {
        var rows = await catalog.GetCategoriesAsync(false, ct);
        return rows.Select(r => new CategoryDto(
            r.Id, r.Name, r.Slug, r.Description, r.ImageUrl, r.DisplayOrder, r.IsActive, r.ProductCount)).ToArray();
    }

    public async Task<CategoryDto> CreateCategoryAsync(CategoryRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) throw new DomainException("Category name is required.");

        var slug = Slug.From(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug!);
        if (await catalog.CategorySlugExistsAsync(slug, null, ct))
            throw new DomainException("A category with this slug already exists.", 409);

        var category = new ProductCategory
        {
            Name = request.Name.Trim(),
            Slug = slug,
            Description = request.Description?.Trim(),
            ImageUrl = request.ImageUrl?.Trim(),
            DisplayOrder = request.DisplayOrder,
            IsActive = request.IsActive
        };

        category.Id = await catalog.CreateCategoryAsync(category, ct);
        return new CategoryDto(category.Id, category.Name, category.Slug, category.Description, category.ImageUrl,
            category.DisplayOrder, category.IsActive, 0);
    }

    public async Task<CategoryDto> UpdateCategoryAsync(int id, CategoryRequest request, CancellationToken ct = default)
    {
        _ = await catalog.GetCategoryByIdAsync(id, ct)
            ?? throw new DomainException("Category not found.", 404);

        if (string.IsNullOrWhiteSpace(request.Name)) throw new DomainException("Category name is required.");

        var slug = Slug.From(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug!);
        if (await catalog.CategorySlugExistsAsync(slug, id, ct))
            throw new DomainException("A category with this slug already exists.", 409);

        var category = new ProductCategory
        {
            Id = id,
            Name = request.Name.Trim(),
            Slug = slug,
            Description = request.Description?.Trim(),
            ImageUrl = request.ImageUrl?.Trim(),
            DisplayOrder = request.DisplayOrder,
            IsActive = request.IsActive
        };

        await catalog.UpdateCategoryAsync(category, ct);
        var count = await catalog.CountCategoryProductsAsync(id, ct);

        return new CategoryDto(category.Id, category.Name, category.Slug, category.Description, category.ImageUrl,
            category.DisplayOrder, category.IsActive, count);
    }

    public async Task DeactivateCategoryAsync(int id, CancellationToken ct = default)
    {
        _ = await catalog.GetCategoryByIdAsync(id, ct) ?? throw new DomainException("Category not found.", 404);

        var products = await catalog.CountCategoryProductsAsync(id, ct);
        if (products > 0)
            throw new DomainException($"This category is used by {products} product(s). Deactivate it instead of deleting.", 409);

        await catalog.DeleteCategoryAsync(id, ct);
    }

    // ---------------- Products ----------------

    public async Task<Paginated<AdminProductRowDto>> ProductsAsync(
        string? search, int? categoryId, bool? active, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var rows = await catalog.ListAdminProductsAsync(
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(), categoryId, active, page, pageSize, ct);

        var items = rows.Items.Select(r => new AdminProductRowDto(
            r.Id, r.Name, r.Slug, r.CategoryName, r.ImageUrl, r.VariantCount, r.MinPrice, r.TotalStock,
            r.IsActive, r.IsFeatured)).ToArray();

        return new Paginated<AdminProductRowDto>(items, rows.Total, page, pageSize);
    }

    public async Task<AdminProductDto> ProductAsync(int id, CancellationToken ct = default) =>
        await ProductDtoAsync(id, ct);

    public async Task<AdminProductDto> CreateProductAsync(
        ProductRequest request, int? actorId, CancellationToken ct = default)
    {
        var error = await ValidateProductAsync(request, null, ct);
        if (error is not null) throw new DomainException(error);

        var product = new Product
        {
            Name = request.Name.Trim(),
            Slug = Slug.From(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug!),
            CategoryId = request.CategoryId,
            ShortDescription = request.ShortDescription?.Trim() ?? string.Empty,
            Description = request.Description?.Trim() ?? string.Empty,
            Ingredients = request.Ingredients?.Trim(),
            UsageStorage = request.UsageStorage?.Trim(),
            IsActive = request.IsActive,
            IsFeatured = request.IsFeatured,
            CreatedAt = DateTime.UtcNow
        };

        var variants = request.Variants.Select(v => new ProductVariant
        {
            Sku = v.Sku.Trim(),
            Size = v.Size.Trim(),
            Volume = v.Volume,
            Unit = string.IsNullOrWhiteSpace(v.Unit) ? "ml" : v.Unit.Trim(),
            Mrp = v.Mrp,
            SalePrice = v.SalePrice,
            StockQuantity = Math.Max(0, v.StockQuantity),
            ReorderLevel = v.ReorderLevel,
            IsActive = v.IsActive
        }).ToList();

        product.Id = await catalog.CreateProductAsync(product, variants, BuildImages(request.Images), ct);

        var saved = await catalog.GetVariantsAsync(product.Id, false, ct);
        foreach (var variant in saved.Where(v => v.StockQuantity > 0))
        {
            await inventory.AddTransactionAsync(new StockTransaction
            {
                ProductVariantId = variant.Id,
                Type = StockMovementType.Receipt,
                Quantity = variant.StockQuantity,
                BalanceAfter = variant.StockQuantity,
                Reason = "Opening stock",
                UserId = actorId,
                CreatedAt = DateTime.UtcNow
            }, ct);
        }

        return await ProductDtoAsync(product.Id, ct);
    }

    public async Task<AdminProductDto> UpdateProductAsync(
        int id, ProductRequest request, int? actorId, CancellationToken ct = default)
    {
        _ = await catalog.GetProductByIdAsync(id, ct)
            ?? throw new DomainException("Product not found.", 404);

        var error = await ValidateProductAsync(request, id, ct);
        if (error is not null) throw new DomainException(error);

        var existingVariants = await catalog.GetVariantsAsync(id, false, ct);

        var product = new Product
        {
            Id = id,
            Name = request.Name.Trim(),
            Slug = Slug.From(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug!),
            CategoryId = request.CategoryId,
            ShortDescription = request.ShortDescription?.Trim() ?? string.Empty,
            Description = request.Description?.Trim() ?? string.Empty,
            Ingredients = request.Ingredients?.Trim(),
            UsageStorage = request.UsageStorage?.Trim(),
            IsActive = request.IsActive,
            IsFeatured = request.IsFeatured
        };

        var upserts = new List<ProductVariant>();
        var keptIds = new HashSet<int>();
        var stockChanges = new List<(int VariantId, int Delta, int Balance)>();

        foreach (var variant in request.Variants)
        {
            if (variant.Id is int variantId)
            {
                var existing = existingVariants.FirstOrDefault(v => v.Id == variantId);
                if (existing is null) continue;

                if (existing.StockQuantity != variant.StockQuantity)
                {
                    stockChanges.Add((variantId, variant.StockQuantity - existing.StockQuantity, variant.StockQuantity));
                }

                upserts.Add(new ProductVariant
                {
                    Id = variantId,
                    ProductId = id,
                    Sku = variant.Sku.Trim(),
                    Size = variant.Size.Trim(),
                    Volume = variant.Volume,
                    Unit = string.IsNullOrWhiteSpace(variant.Unit) ? "ml" : variant.Unit.Trim(),
                    Mrp = variant.Mrp,
                    SalePrice = variant.SalePrice,
                    StockQuantity = variant.StockQuantity,
                    ReorderLevel = variant.ReorderLevel,
                    IsActive = variant.IsActive
                });

                keptIds.Add(variantId);
            }
            else
            {
                upserts.Add(new ProductVariant
                {
                    ProductId = id,
                    Sku = variant.Sku.Trim(),
                    Size = variant.Size.Trim(),
                    Volume = variant.Volume,
                    Unit = string.IsNullOrWhiteSpace(variant.Unit) ? "ml" : variant.Unit.Trim(),
                    Mrp = variant.Mrp,
                    SalePrice = variant.SalePrice,
                    StockQuantity = Math.Max(0, variant.StockQuantity),
                    ReorderLevel = variant.ReorderLevel,
                    IsActive = variant.IsActive
                });
            }
        }

        await catalog.UpdateProductAsync(product, upserts, BuildImages(request.Images), ct);
        await catalog.RemoveVariantsAsync(id, keptIds, ct);

        foreach (var (variantId, delta, balance) in stockChanges)
        {
            await inventory.AddTransactionAsync(new StockTransaction
            {
                ProductVariantId = variantId,
                Type = StockMovementType.Adjustment,
                Quantity = delta,
                BalanceAfter = balance,
                Reason = "Edited in product form",
                UserId = actorId,
                CreatedAt = DateTime.UtcNow
            }, ct);
        }

        return await ProductDtoAsync(id, ct);
    }

    public async Task DeactivateProductAsync(int id, CancellationToken ct = default)
    {
        _ = await catalog.GetProductByIdAsync(id, ct) ?? throw new DomainException("Product not found.", 404);
        await catalog.DeactivateProductAsync(id, ct);
    }

    private async Task<AdminProductDto> ProductDtoAsync(int id, CancellationToken ct)
    {
        var product = await catalog.GetProductByIdAsync(id, ct)
                      ?? throw new DomainException("Product not found.", 404);

        var variants = await catalog.GetVariantsAsync(id, false, ct);
        var images = await catalog.GetImagesAsync([id], ct);

        return new AdminProductDto(
            product.Id,
            product.Name,
            product.Slug,
            product.CategoryId,
            product.CategoryName,
            product.ShortDescription,
            product.Description,
            product.Ingredients,
            product.UsageStorage,
            product.IsActive,
            product.IsFeatured,
            product.CreatedAt,
            variants.Select(v => v.ToDto()).ToArray(),
            images.Select(i => i.ToDto()).ToArray(),
            product.Rating,
            product.ReviewCount);
    }

    private async Task<string?> ValidateProductAsync(ProductRequest request, int? productId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) return "Product name is required.";
        if (!await catalog.CategoryExistsAsync(request.CategoryId, ct)) return "Choose a valid category.";
        if (request.Variants.Length == 0) return "Add at least one pack size.";

        if (request.Variants.Select(v => v.Sku.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count()
            != request.Variants.Length)
            return "Each pack size needs a unique SKU.";

        foreach (var variant in request.Variants)
        {
            if (string.IsNullOrWhiteSpace(variant.Sku)) return "SKU is required for every pack size.";
            if (string.IsNullOrWhiteSpace(variant.Size)) return "Pack size is required.";
            if (variant.Mrp < 0 || variant.SalePrice < 0) return "Prices cannot be negative.";
            if (variant.SalePrice > variant.Mrp) return "Sale price cannot exceed MRP.";
            if (variant.StockQuantity < 0) return "Stock cannot be negative.";
            if (variant.ReorderLevel < 0) return "Reorder level cannot be negative.";

            if (await catalog.SkuExistsAsync(variant.Sku.Trim(), variant.Id, ct))
                return $"SKU {variant.Sku.Trim()} is already used by another product.";
        }

        var slug = Slug.From(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug!);
        if (await catalog.ProductSlugExistsAsync(slug, productId, ct))
            return "A product with this slug already exists.";

        return null;
    }

    private static List<ProductImage> BuildImages(ProductImageRequest[] images)
    {
        var result = new List<ProductImage>();
        var hasPrimary = images.Any(i => i.IsPrimary);

        for (var i = 0; i < images.Length; i++)
        {
            result.Add(new ProductImage
            {
                Url = images[i].Url.Trim(),
                AltText = images[i].AltText,
                DisplayOrder = images[i].DisplayOrder == 0 ? i : images[i].DisplayOrder,
                IsPrimary = images[i].IsPrimary || (i == 0 && !hasPrimary)
            });
        }

        return result;
    }
}
