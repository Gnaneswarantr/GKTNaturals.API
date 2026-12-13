using Dapper;
using GktNaturals.Api.Domain;
using GktNaturals.Api.Infrastructure;
using Microsoft.Data.SqlClient;

namespace GktNaturals.Api.Database;

/// <summary>Dapper-based demo data, equivalent to the original EF seeder.</summary>
public static class SeedData
{
  private static readonly (string Key, string Module, string Description)[] PermissionList =
  [
    ("dashboard.view", "Dashboard", "View business dashboard"),
    ("catalog.view", "Catalogue", "View products and categories"),
    ("catalog.manage", "Catalogue", "Create and edit products and categories"),
    ("inventory.view", "Inventory", "View stock levels"),
    ("inventory.manage", "Inventory", "Adjust stock and receive goods"),
    ("orders.view", "Orders", "View orders"),
    ("orders.manage", "Orders", "Process, dispatch and cancel orders"),
    ("customers.view", "Customers", "View customer accounts"),
    ("customers.manage", "Customers", "Change customer account status"),
    ("delivery.view", "Delivery", "View delivery zones and dispatch"),
    ("delivery.manage", "Delivery", "Edit zones and assign deliveries"),
    ("offers.view", "Offers", "View coupons, combos and content"),
    ("offers.manage", "Offers", "Create and edit coupons, combos and content"),
    ("reports.view", "Reports", "View and export reports"),
    ("users.view", "Users", "View staff and roles"),
    ("users.manage", "Users", "Manage staff, roles and permissions"),
    ("settings.view", "Settings", "View store settings"),
    ("settings.manage", "Settings", "Update store settings")
  ];

  public static async Task SeedAsync(SqlConnection connection)
  {
    await using var tx = await connection.BeginTransactionAsync();

    foreach (var permission in PermissionList)
    {
      await connection.ExecuteAsync(
        "INSERT INTO dbo.Permissions ([Key], Module, Description) VALUES (@Key, @Module, @Description)",
        new { Key = permission.Key, Module = permission.Module, Description = permission.Description }, tx);
    }

    var all = PermissionList.Select(p => p.Key).ToArray();
    var rolePermissions = new Dictionary<string, string[]>
    {
      ["Admin"] = all,
      ["Manager"] =
      [
        "dashboard.view", "catalog.view", "catalog.manage", "inventory.view", "inventory.manage",
        "orders.view", "orders.manage", "customers.view", "delivery.view", "delivery.manage",
        "offers.view", "offers.manage", "reports.view"
      ],
      ["Support"] =
      [
        "dashboard.view", "catalog.view", "orders.view", "customers.view", "delivery.view", "offers.view"
      ],
      ["Customer"] = []
    };

    var roles = new Dictionary<string, int>();
    foreach (var (name, permissions) in rolePermissions)
    {
      var description = name switch
      {
        "Admin" => "Full access to every module including staff and settings.",
        "Manager" => "Runs catalogue, inventory, orders, delivery and offers.",
        "Support" => "Read-only access for customer service.",
        _ => "Storefront customer."
      };

      var roleId = await connection.ExecuteScalarAsync<int>(
        "INSERT INTO dbo.Roles (Name, Description, IsSystem) VALUES (@name, @description, 1); SELECT CAST(SCOPE_IDENTITY() AS INT);",
        new { name, description }, tx);
      roles[name] = roleId;

      foreach (var permission in permissions)
      {
        await connection.ExecuteAsync(
          "INSERT INTO dbo.RolePermissions (RoleId, PermissionKey) VALUES (@roleId, @permission)",
          new { roleId, permission }, tx);
      }
    }

    async Task<int> AddUserAsync(string fullName, string mobile, string email, string password, string role, int monthsAgo = 0)
    {
      var createdAt = DateTime.UtcNow.AddMonths(-monthsAgo);
      return await connection.ExecuteScalarAsync<int>(
        """
        INSERT INTO dbo.Users (FullName, Mobile, Email, PasswordHash, RoleId, IsActive, CreatedAt)
        VALUES (@fullName, @mobile, @email, @hash, @roleId, 1, @createdAt);
        SELECT CAST(SCOPE_IDENTITY() AS INT);
        """,
        new
        {
          fullName,
          mobile,
          email,
          hash = PasswordHasher.Hash(password),
          roleId = roles[role],
          createdAt
        }, tx);
    }

    var adminId = await AddUserAsync("Admin", "9876543210", "admin@naturals.in", "Admin@123", "Admin");
    await AddUserAsync("Meera Raghavan", "9876543211", "manager@naturals.in", "Manager@123", "Manager");
    await AddUserAsync("Karthik Iyer", "9876543212", "support@naturals.in", "Support@123", "Support");
    var priyaId = await AddUserAsync("Priya Raman", "9876500001", "priya@example.com", "Customer@123", "Customer", 5);
    var arunId = await AddUserAsync("Arun Kumar", "9876500002", "arun@example.com", "Customer@123", "Customer", 2);

    async Task<int> AddAddressAsync(int userId, string recipient, string phone, string line1, string? line2, string? landmark, string city, string state, string pincode)
    {
      return await connection.ExecuteScalarAsync<int>(
        """
        INSERT INTO dbo.CustomerAddresses
          (UserId, RecipientName, Phone, Line1, Line2, Landmark, City, State, Pincode, IsDefault, CreatedAt)
        VALUES (@userId, @recipient, @phone, @line1, @line2, @landmark, @city, @state, @pincode, 1, @createdAt);
        SELECT CAST(SCOPE_IDENTITY() AS INT);
        """,
        new { userId, recipient, phone, line1, line2, landmark, city, state, pincode, createdAt = DateTime.UtcNow }, tx);
    }

    var priyaAddressId = await AddAddressAsync(priyaId, "Priya Raman", "9876500001", "24, Lake View Apartments",
      "RS Puram", "Near Bharathiar Park", "Coimbatore", "Tamil Nadu", "641002");
    var arunAddressId = await AddAddressAsync(arunId, "Arun Kumar", "9876500002", "Flat 3B, Green Meadows",
      null, "Opposite Metro Station", "Bengaluru", "Karnataka", "560001");

    var priyaAddress = new CustomerAddress
    {
      Id = priyaAddressId, RecipientName = "Priya Raman", Phone = "9876500001", Line1 = "24, Lake View Apartments",
      Line2 = "RS Puram", Landmark = "Near Bharathiar Park", City = "Coimbatore", State = "Tamil Nadu", Pincode = "641002"
    };
    var arunAddress = new CustomerAddress
    {
      Id = arunAddressId, RecipientName = "Arun Kumar", Phone = "9876500002", Line1 = "Flat 3B, Green Meadows",
      Landmark = "Opposite Metro Station", City = "Bengaluru", State = "Karnataka", Pincode = "560001"
    };

    async Task<int> AddCategoryAsync(string name, string slug, string description, string image, int order)
    {
      return await connection.ExecuteScalarAsync<int>(
        """
        INSERT INTO dbo.ProductCategories (Name, Slug, Description, ImageUrl, DisplayOrder, IsActive)
        VALUES (@name, @slug, @description, @image, @order, 1);
        SELECT CAST(SCOPE_IDENTITY() AS INT);
        """,
        new { name, slug, description, image, order }, tx);
    }

    var oilsCat = await AddCategoryAsync("Cold Pressed Oils", "cold-pressed-oils",
      "Traditional chekku cold-pressed oils for cooking and wellness.",
      "/images/products/cold-pressed-oils.jpg", 1);
    var gheeCat = await AddCategoryAsync("Bilona Ghee", "bilona-ghee",
      "Ancient bilona curd-churned cow and buffalo ghee.",
      "/images/products/bilona-ghee.jpg", 2);
    var honeyCat = await AddCategoryAsync("Natural Honey", "natural-honey",
      "Raw forest, tulsi, himalayan and specialty honeys.",
      "/images/products/natural-honey.jpg", 3);
    var maltsCat = await AddCategoryAsync("Health Mix & Malts", "health-mix-malts",
      "Nutrient-rich malts, health mixes and millet porridges.",
      "/images/products/health-mix-malts.jpg", 4);
    var riceCat = await AddCategoryAsync("Rice, Flakes & Millets", "rice-flakes-millets",
      "Heritage rice, flakes and millet grains.",
      "/images/products/rice-flakes-millets.jpg", 5);
    var jaggeryCat = await AddCategoryAsync("Jaggery & Palm", "jaggery-palm",
      "Country sugar, palm jaggery and palm sugar products.",
      "/images/products/jaggery-palm.jpg", 6);
    var dryfruitsCat = await AddCategoryAsync("Dry Fruits & Nuts", "dry-fruits-nuts",
      "Premium almonds, cashews, figs, raisins and dates.",
      "/images/products/dry-fruits-nuts.jpg", 7);
    var herbalCat = await AddCategoryAsync("Herbal Products", "herbal-products",
      "Traditional herbal drinks, kudineer and wellness powders.",
      "/images/products/herbal-products.jpg", 8);
    var floursCat = await AddCategoryAsync("Flours & Kanji", "flours-kanji",
      "Idiyappam, puttu, dosa mixes and kanji porridges.",
      "/images/products/flours-kanji.jpg", 9);
    var appalamCat = await AddCategoryAsync("Appalam & Vathal", "appalam-vathal",
      "Crisp appalam, vadagam and sun-dried vathal.",
      "/images/products/appalam-vathal.jpg", 10);

    var skus = new Dictionary<string, int>();

    async Task<int> AddProductAsync(
      string name, string slug, int categoryId, string shortDescription, string description,
      string ingredients, string usageStorage, string imageUrl, string altText,
      (string Sku, string Size, decimal Volume, decimal Mrp, decimal SalePrice, int Stock, int Reorder)[] variants)
    {
      var productId = await connection.ExecuteScalarAsync<int>(
        """
        INSERT INTO dbo.Products
          (Name, Slug, CategoryId, ShortDescription, Description, Ingredients, UsageStorage, IsActive, IsFeatured, CreatedAt)
        VALUES (@name, @slug, @categoryId, @shortDescription, @description, @ingredients, @usageStorage, 1, 1, @createdAt);
        SELECT CAST(SCOPE_IDENTITY() AS INT);
        """,
        new { name, slug, categoryId, shortDescription, description, ingredients, usageStorage, createdAt = DateTime.UtcNow }, tx);

      await connection.ExecuteAsync(
        """
        INSERT INTO dbo.ProductImages (ProductId, Url, AltText, DisplayOrder, IsPrimary)
        VALUES (@productId, @imageUrl, @altText, 0, 1)
        """,
        new { productId, imageUrl, altText }, tx);

      foreach (var variant in variants)
      {
        var variantId = await connection.ExecuteScalarAsync<int>(
          """
          INSERT INTO dbo.ProductVariants
            (ProductId, Sku, Size, Volume, Unit, Mrp, SalePrice, StockQuantity, ReservedQuantity, ReorderLevel, IsActive)
          VALUES (@productId, @sku, @size, @volume, 'g', @mrp, @salePrice, @stock, 0, @reorder, 1);
          SELECT CAST(SCOPE_IDENTITY() AS INT);
          """,
          new
          {
            productId,
            sku = variant.Sku,
            size = variant.Size,
            volume = variant.Volume,
            mrp = variant.Mrp,
            salePrice = variant.SalePrice,
            stock = variant.Stock,
            reorder = variant.Reorder
          }, tx);
        skus[variant.Sku] = variantId;
      }

      return productId;
    }

    var nallennaiProductId = await AddProductAsync(
      "Checku Nallennai (Karuppatti)", "checku-nallennai-karuppatti", oilsCat,
      "Traditional chekku sesame oil with palm jaggery.",
      "Extracted from sesame seeds using traditional wooden chekku method.",
      "Sesame Seeds and Palm Jaggery",
      "Store in a cool, dry place away from direct sunlight.",
      "/images/products/nallennai.jpg", "checku nallennai bottle",
      [("KVN-NALL-250", "250ml", 250m, 95m, 95m, 100, 20), ("KVN-NALL-500", "500ml", 500m, 180m, 180m, 80, 20), ("KVN-NALL-1L", "1L", 1000m, 350m, 350m, 60, 20), ("KVN-NALL-15K", "15 Kg Tin", 15000m, 5000m, 5000m, 10, 5)]);

    await AddProductAsync(
      "Checku Kadalennai", "checku-kadalennai", oilsCat,
      "Traditional chekku groundnut oil.",
      "Extracted from groundnuts using traditional wooden chekku method.",
      "Groundnuts",
      "Store in a cool, dry place away from direct sunlight.",
      "/images/products/kadalennai.jpg", "checku kadalennai bottle",
      [("KVN-KADAL-250", "250ml", 250m, 65m, 65m, 100, 20), ("KVN-KADAL-500", "500ml", 500m, 125m, 125m, 80, 20), ("KVN-KADAL-1L", "1L", 1000m, 240m, 240m, 60, 20)]);

    await AddProductAsync(
      "Checku Thengai Ennai", "checku-thengai-ennai", oilsCat,
      "Traditional chekku coconut oil.",
      "Extracted from coconut copra using traditional wooden chekku method.",
      "Coconut Copra",
      "Store in a cool, dry place away from direct sunlight.",
      "/images/products/thengai-ennai.jpg", "checku thengai ennai bottle",
      [("KVN-THEN-250", "250ml", 250m, 95m, 95m, 100, 20), ("KVN-THEN-500", "500ml", 500m, 180m, 180m, 80, 20), ("KVN-THEN-1L", "1L", 1000m, 350m, 350m, 60, 20)]);

    await AddProductAsync(
      "Village Pure Cow Ghee", "village-pure-cow-ghee", gheeCat,
      "Traditional bilona curd-churned village cow ghee.",
      "Village Cow Ghee is traditionally prepared following the ancient Bilona method.",
      "100% Pure Fresh Cow Milk",
      "Store in a cool, dry place. No refrigeration needed.",
      "/images/products/village-cow-ghee.jpg", "village cow ghee jar",
      [("KVN-GHEE-COW-100", "100ml", 100m, 120m, 120m, 80, 20), ("KVN-GHEE-COW-250", "250ml", 250m, 250m, 250m, 60, 20), ("KVN-GHEE-COW-500", "500ml", 500m, 450m, 450m, 50, 20), ("KVN-GHEE-COW-1L", "1L", 1000m, 900m, 900m, 40, 20)]);

    var honeyProductId = await AddProductAsync(
      "Malai Thean (Wild Forest Honey)", "malai-thean", honeyCat,
      "Raw wild forest honey.",
      "Carefully harvested natural wild forest honey with rich dark amber hue.",
      "100% Pure Natural Forest Honey",
      "Store in a cool, dry place away from direct sunlight.",
      "/images/products/malai-thean.jpg", "malai thean jar",
      [("KVN-HONEY-MALAI-100", "100g", 100m, 70m, 70m, 80, 20), ("KVN-HONEY-MALAI-250", "250g", 250m, 150m, 150m, 60, 20), ("KVN-HONEY-MALAI-500", "500g", 500m, 300m, 300m, 40, 20)]);

    await AddProductAsync(
      "ABC Malt", "abc-malt", maltsCat,
      "Apple, beetroot and carrot malt.",
      "A blend featuring apple, beetroot and carrot ingredients.",
      "Apple, Beetroot and Carrot",
      "Mix with warm milk or water. Store in a cool, dry place.",
      "/images/products/abc-malt.jpg", "abc malt pack",
      [("KVN-ABC-MALT-100", "100g", 100m, 150m, 150m, 80, 20), ("KVN-ABC-MALT-250", "250g", 250m, 350m, 350m, 60, 20)]);

    await AddProductAsync(
      "Sathu Maavu (Multi Millet Health Mix)", "sathu-maavu", maltsCat,
      "Traditional multi-ingredient health mix.",
      "A traditional multi-ingredient health mix prepared with selected millets, grains and nuts.",
      "Selected Millets, Grains & Nuts",
      "Mix with warm milk or water. Store in a cool, dry place.",
      "/images/products/sathu-maavu.jpg", "sathu maavu pack",
      [("KVN-SATHU-400", "400g", 400m, 200m, 200m, 70, 20)]);

    await AddProductAsync(
      "Karuppu Kavuni Rice (Black Rice)", "karuppu-kavuni-rice", riceCat,
      "Traditional South Indian black rice.",
      "Traditional South Indian Karuppu Kavuni black rice packed by GKT Naturals.",
      "Karuppu Kavuni Rice",
      "Store in a cool, dry place.",
      "/images/products/karuppu-kavuni-rice.jpg", "karuppu kavuni rice pack",
      [("KVN-KK-RICE-1KG", "1 Kg", 1000m, 220m, 220m, 60, 20)]);

    await AddProductAsync(
      "Naattu Sakkarai (Natural Jaggery Powder)", "naattu-sakkarai", jaggeryCat,
      "Unrefined country sugar.",
      "Unrefined and unbleached country sugar prepared from sugarcane juice.",
      "Sugarcane Juice",
      "Store in an airtight container in a cool, dry place.",
      "/images/products/naattu-sakkarai.jpg", "naattu sakkarai pack",
      [("KVN-SAKKARAI-500", "500g", 500m, 50m, 50m, 100, 20), ("KVN-SAKKARAI-1KG", "1Kg", 1000m, 90m, 90m, 80, 20)]);

    await AddProductAsync(
      "California Badam (Almonds)", "california-badam", dryfruitsCat,
      "Premium California almonds.",
      "Carefully selected premium California almonds packed by GKT Naturals.",
      "California Almonds",
      "Store in an airtight container in a cool, dry place.",
      "/images/products/california-badam.jpg", "california badam pack",
      [("KVN-BADAM-1KG", "1 Kg", 1000m, 1200m, 1200m, 40, 20)]);

    await AddProductAsync(
      "Kabasuram Kudineer Choornam / Drink", "kabasuram-kudineer", herbalCat,
      "Traditional herbal decoction blend.",
      "Traditional herbal decoction blend prepared and packed by GKT Naturals.",
      "Traditional Herbal Herbs (Kabasura Ingredients)",
      "Store in a cool, dry place.",
      "/images/products/kabasuram.jpg", "kabasuram kudineer pack",
      [("KVN-KABASURAM-50", "50g", 50m, 50m, 50m, 60, 20)]);

    await AddProductAsync(
      "Idiappa Maavu (Pacharisi)", "idiappa-maavu", floursCat,
      "Fine rice flour for idiyappam.",
      "Specially prepared fine rice flour for making soft string hoppers.",
      "Raw Rice",
      "Store in a cool, dry place.",
      "/images/products/idiappa-maavu.jpg", "idiappa maavu pack",
      [("KVN-IDIAPPA-500", "500g", 500m, 70m, 70m, 80, 20)]);

    await AddProductAsync(
      "Traditional Appalam (Pappadam)", "traditional-appalam", appalamCat,
      "Handmade appalam.",
      "Crisp and authentic handmade appalam made with black gram flour.",
      "Urad Flour, Salt, Oil and Asafoetida",
      "Store in a cool, dry place.",
      "/images/products/appalam.jpg", "traditional appalam pack",
      [("KVN-APPALAM-100", "100g", 100m, 35m, 35m, 100, 20), ("KVN-APPALAM-250", "250g", 250m, 80m, 80m, 80, 20)]);

    var comboId = await connection.ExecuteScalarAsync<int>(
      """
      INSERT INTO dbo.Combos (Name, Slug, Description, ImageUrl, ComboPrice, StartsAt, EndsAt, IsActive)
      VALUES ('Starter Pack', 'starter-pack',
          'Nallennai 250ml, Village Cow Ghee 250ml and Malai Thean 250g — a starter bundle.',
          '/images/products/nallennai.jpg', 495, @startsAt, @endsAt, 1);
      SELECT CAST(SCOPE_IDENTITY() AS INT);
      """,
      new { startsAt = DateTime.UtcNow.AddDays(-10), endsAt = DateTime.UtcNow.AddDays(60) }, tx);

    foreach (var sku in new[] { "KVN-NALL-250", "KVN-GHEE-COW-250", "KVN-HONEY-MALAI-250" })
    {
      await connection.ExecuteAsync(
        "INSERT INTO dbo.ComboItems (ComboId, ProductVariantId, Quantity) VALUES (@comboId, @variantId, 1)",
        new { comboId, variantId = skus[sku] }, tx);
    }
    await connection.ExecuteAsync(
      """
      INSERT INTO dbo.Coupons
        (Code, Description, Type, Value, MinimumOrderAmount, MaxDiscountAmount, StartsAt, EndsAt, UsageLimit, PerCustomerLimit, IsActive)
      VALUES ('WELCOME15', 'Rs.15 off your order above Rs.199.', 2, 15, 199, 15, @startsAt, @endsAt, 500, 1, 1)
      """,
      new { startsAt = DateTime.UtcNow.AddDays(-30), endsAt = DateTime.UtcNow.AddDays(120) }, tx);

    await connection.ExecuteAsync(
      """
      INSERT INTO dbo.Banners
        (Title, Subtitle, DesktopImageUrl, MobileImageUrl, CtaLabel, CtaUrl, DisplayOrder, StartsAt, EndsAt, IsActive)
      VALUES ('Pure by Nature. Healthy by Choice.',
          'Traditional cold-pressed oils, bilona ghee, raw honey and heritage grains.',
          '/images/hero-botanical.jpg', '/images/hero-botanical.jpg', 'Explore catalogue', '/products', 1,
          @startsAt, @endsAt, 1)
      """,
      new { startsAt = DateTime.UtcNow.AddDays(-30), endsAt = DateTime.UtcNow.AddDays(180) }, tx);

    async Task<int> AddZoneAsync(string name, decimal fee, decimal threshold, int days, string[] pincodes)
    {
      var zoneId = await connection.ExecuteScalarAsync<int>(
        """
        INSERT INTO dbo.DeliveryZones (Name, DeliveryFee, FreeDeliveryThreshold, EstimatedDays, IsActive)
        VALUES (@name, @fee, @threshold, @days, 1);
        SELECT CAST(SCOPE_IDENTITY() AS INT);
        """,
        new { name, fee, threshold, days }, tx);

      foreach (var pincode in pincodes)
      {
        await connection.ExecuteAsync(
          "INSERT INTO dbo.ServiceablePincodes (DeliveryZoneId, Pincode) VALUES (@zoneId, @pincode)",
          new { zoneId, pincode }, tx);
      }

      return zoneId;
    }

    var metroZoneId = await AddZoneAsync("Tamil Nadu Metro", 49m, 999m, 2,
      ["641001", "641002", "641012", "600001", "600002", "600042"]);
    var southZoneId = await AddZoneAsync("South India", 79m, 1499m, 4,
      ["560001", "560034", "500081", "682001", "695001"]);

    await AddPageAsync("about", "About",
      "<p>GKT Naturals was founded in 2018 with a simple purpose - to bring back the purity and nutrition of traditional foods to every home. We offer products made from high-quality natural ingredients using time-tested traditional methods: cold-pressed oils, bilona cow ghee, raw forest honey, malts and heritage grains.</p><p>FSSAI Reg: 12345678901234. Pure by Nature. Healthy by Choice.</p>");
    await AddPageAsync("delivery", "Delivery and shipping",
      "<p>Orders are typically processed within 1-2 business days and delivered within 3-7 business days depending on your location. You receive a tracking link once your order ships. Delivery is free on every order across India.</p>");
    await AddPageAsync("returns", "Returns and refunds",
      "<p>We accept returns within 7 days of delivery for unopened, unused products. Contact our support team with your order number to start the process. If something is wrong with your order, contact us and we will help.</p>");
    await AddPageAsync("privacy", "Privacy policy",
      "<p>We collect only the details needed to process your order: name, mobile number, email and delivery address. We never sell customer data. Payment card and UPI credentials are handled by our payment gateway and never stored on our servers.</p>");
    await AddPageAsync("terms", "Terms of service",
      "<p>By placing an order you confirm the delivery details are accurate and that you are 18 years or older. Prices include applicable GST. We may cancel an order if stock is unavailable, and any payment collected will be refunded in full.</p>");
    await AddPageAsync("faq", "Frequently asked questions",
      "<p><strong>What is GKT Naturals?</strong> GKT Naturals makes traditional natural products in India: ABC Malt health drink, Millet Health Mix, Nalangu Maavu herbal bath powder, face packs and jaggery powder. We deliver free across India.</p><p><strong>What is ABC Malt?</strong> ABC Malt is a health drink mix made from apple, beetroot and carrot, with nuts and spices. Mix it with warm milk or water. It suits children, adults and seniors.</p><p><strong>What is Nalangu Maavu?</strong> Nalangu Maavu is a traditional bath powder made from more than 30 natural herbs. Mix it with water into a paste and use it in place of soap.</p><p><strong>How much does delivery cost?</strong> Delivery is free on every order across India.</p><p><strong>How can I pay?</strong> You can pay by UPI (GPay, PhonePe or Paytm), debit card, credit card or net banking.</p>");

    async Task AddPageAsync(string slug, string title, string body)
    {
      await connection.ExecuteAsync(
        """
        INSERT INTO dbo.StaticPages (Slug, Title, BodyHtml, IsPublished, UpdatedAt)
        VALUES (@slug, @title, @body, 1, @updatedAt)
        """,
        new { slug, title, body, updatedAt = DateTime.UtcNow }, tx);
    }

    var now = DateTime.UtcNow;

    async Task<int> AddOrderAsync(
      int userId, string orderNumber, DateTime placedAt, OrderStatus status, PaymentStatus paymentStatus,
      PaymentMethod method, (string Name, string Size, string Sku, decimal Price, int Qty, string Image)[] items,
      decimal deliveryFee, decimal discount, decimal tax, string? couponCode, CustomerAddress address)
    {
      var subTotal = items.Sum(i => i.Price * i.Qty);
      var orderId = await connection.ExecuteScalarAsync<int>(
        """
        INSERT INTO dbo.SalesOrders
          (OrderNumber, UserId, Status, PaymentStatus, PaymentMethod, SubTotal, DiscountTotal, DeliveryFee, TaxTotal,
           GrandTotal, CouponCode, RecipientName, Phone, Line1, Line2, Landmark, City, State, Pincode, PlacedAt)
        VALUES (@orderNumber, @userId, @status, @paymentStatus, @method, @subTotal, @discount, @deliveryFee, @tax,
            @grandTotal, @couponCode, @recipientName, @phone, @line1, @line2, @landmark, @city, @state, @pincode, @placedAt);
        SELECT CAST(SCOPE_IDENTITY() AS INT);
        """,
        new
        {
          orderNumber,
          userId,
          status = (int)status,
          paymentStatus = (int)paymentStatus,
          method = (int)method,
          subTotal,
          discount,
          deliveryFee,
          tax,
          grandTotal = subTotal - discount + deliveryFee + tax,
          couponCode,
          recipientName = address.RecipientName,
          phone = address.Phone,
          line1 = address.Line1,
          line2 = address.Line2,
          landmark = address.Landmark,
          city = address.City,
          state = address.State,
          pincode = address.Pincode,
          placedAt
        }, tx);

      foreach (var item in items)
      {
        await connection.ExecuteAsync(
          """
          INSERT INTO dbo.SalesOrderItems
            (OrderId, ProductName, VariantSize, Sku, UnitPrice, Quantity, LineTotal, ImageUrl)
          VALUES (@orderId, @name, @size, @sku, @price, @qty, @lineTotal, @image)
          """,
          new
          {
            orderId,
            name = item.Name,
            size = item.Size,
            sku = item.Sku,
            price = item.Price,
            qty = item.Qty,
            lineTotal = item.Price * item.Qty,
            image = item.Image
          }, tx);
      }

      return orderId;
    }

    async Task AddHistoryAsync(int orderId, int status, DateTime at, string note)
    {
      await connection.ExecuteAsync(
        """
        INSERT INTO dbo.OrderStatusHistories (OrderId, Status, Note, ChangedAt)
        VALUES (@orderId, @status, @note, @at)
        """,
        new { orderId, status, note, at }, tx);
    }

    var order1Id = await AddOrderAsync(priyaId, "24112000001", now.AddDays(-16), OrderStatus.Delivered, PaymentStatus.Paid,
      PaymentMethod.Upi,
      [
        ("Checku Nallennai (Karuppatti)", "250ml", "KVN-NALL-250", 95m, 1, "/images/products/nallennai.jpg"),
        ("Malai Thean (Wild Forest Honey)", "250g", "KVN-HONEY-MALAI-250", 150m, 1, "/images/products/malai-thean.jpg")
      ],
      49m, 0m, 59.50m, null, priyaAddress);
    await connection.ExecuteAsync("UPDATE dbo.SalesOrders SET DeliveredAt=@at WHERE Id=@id",
      new { at = now.AddDays(-14), id = order1Id }, tx);
    await AddHistoryAsync(order1Id, (int)OrderStatus.Delivered, now.AddDays(-16), "Order placed.");
    await AddHistoryAsync(order1Id, (int)OrderStatus.Delivered, now.AddDays(-16).AddMinutes(12), "UPI payment received.");
    await AddHistoryAsync(order1Id, (int)OrderStatus.Delivered, now.AddDays(-15), "Order confirmed.");
    await AddHistoryAsync(order1Id, (int)OrderStatus.Delivered, now.AddDays(-15).AddHours(4), "Packed and handed to logistics.");
    await AddHistoryAsync(order1Id, (int)OrderStatus.Delivered, now.AddDays(-14).AddHours(6), "Out for delivery.");
    await AddHistoryAsync(order1Id, (int)OrderStatus.Delivered, now.AddDays(-14).AddHours(9), "Delivered.");

    var order2Id = await AddOrderAsync(arunId, "24120100002", now.AddDays(-4), OrderStatus.Shipped, PaymentStatus.Paid,
      PaymentMethod.Upi,
      [("Village Pure Cow Ghee", "250ml", "KVN-GHEE-COW-250", 250m, 1, "/images/products/village-cow-ghee.jpg")],
      79m, 36m, 18m, "WELCOME15", arunAddress);
    await AddHistoryAsync(order2Id, (int)OrderStatus.Shipped, now.AddDays(-4), "Order placed with coupon WELCOME15.");
    await AddHistoryAsync(order2Id, (int)OrderStatus.Shipped, now.AddDays(-4).AddMinutes(3), "UPI payment received.");
    await AddHistoryAsync(order2Id, (int)OrderStatus.Shipped, now.AddDays(-3), "Packed and handed to logistics.");
    await AddHistoryAsync(order2Id, (int)OrderStatus.Shipped, now.AddDays(-2), "Shipped. Tracking: GKT-TRK-8841");

    var order3Id = await AddOrderAsync(priyaId, "24120600003", now.AddHours(-30), OrderStatus.Placed, PaymentStatus.Pending,
      PaymentMethod.Cod,
      [("Naattu Sakkarai (Natural Jaggery Powder)", "500g", "KVN-SAKKARAI-500", 50m, 2, "/images/products/naattu-sakkarai.jpg")],
      49m, 0m, 33.50m, null, priyaAddress);
    await AddHistoryAsync(order3Id, (int)OrderStatus.Placed, now.AddHours(-30), "Order placed. Cash on Delivery.");

    var order1Total = 95m + 150m + 49m + 59.50m;
    var order2Total = 250m - 25m + 79m + 12.5m;
    var order3Total = 50m * 2 + 49m + 5m;

    await connection.ExecuteAsync(
      """
      INSERT INTO dbo.Payments (OrderId, Method, Status, Amount, GatewayOrderId, GatewayPaymentId, CreatedAt, PaidAt)
      VALUES (@order1Id, 1, 2, @amount, 'upi_seed_order_1', 'pay_seed_1', @createdAt, @paidAt)
      """,
      new
      {
        order1Id,
        amount = order1Total,
        createdAt = now.AddDays(-16),
        paidAt = now.AddDays(-16).AddMinutes(12)
      }, tx);

    await connection.ExecuteAsync(
      """
      INSERT INTO dbo.Payments (OrderId, Method, Status, Amount, GatewayOrderId, GatewayPaymentId, CreatedAt, PaidAt)
      VALUES (@order2Id, 1, 2, @amount, 'upi_seed_order_2', 'pay_seed_2', @createdAt, @paidAt)
      """,
      new
      {
        order2Id,
        amount = order2Total,
        createdAt = now.AddDays(-4),
        paidAt = now.AddDays(-4).AddMinutes(3)
      }, tx);

    await connection.ExecuteAsync(
      """
      INSERT INTO dbo.Payments (OrderId, Method, Status, Amount, CreatedAt)
      VALUES (@order3Id, 2, 1, @amount, @createdAt)
      """,
      new { order3Id, amount = order3Total, createdAt = now.AddHours(-30) }, tx);

    var delivery2Id = await connection.ExecuteScalarAsync<int>(
      """
      INSERT INTO dbo.Deliveries
        (OrderId, DeliveryZoneId, AssigneeName, AssigneePhone, TrackingReference, Status, DispatchedAt)
      VALUES (@order2Id, @southZoneId, 'Suresh B', '9845012345', 'GKT-TRK-8841', 3, @dispatchedAt);
      SELECT CAST(SCOPE_IDENTITY() AS INT);
      """,
      new { order2Id, southZoneId, dispatchedAt = now.AddDays(-2) }, tx);

    await connection.ExecuteAsync(
      """
      INSERT INTO dbo.DeliveryStatusHistories (DeliveryId, Status, Note, ChangedAt)
      VALUES (@delivery2Id, 2, 'Assigned to Suresh B', @assignedAt), (@delivery2Id, 3, 'Out for delivery', @outAt)
      """,
      new { delivery2Id, assignedAt = now.AddDays(-2), outAt = now.AddHours(-12) }, tx);

    var delivery1Id = await connection.ExecuteScalarAsync<int>(
      """
      INSERT INTO dbo.Deliveries
        (OrderId, DeliveryZoneId, AssigneeName, TrackingReference, Status, DispatchedAt, DeliveredAt)
      VALUES (@order1Id, @metroZoneId, 'Ravi M', 'GKT-TRK-7712', 4, @dispatchedAt, @deliveredAt);
      SELECT CAST(SCOPE_IDENTITY() AS INT);
      """,
      new
      {
        order1Id,
        metroZoneId,
        dispatchedAt = now.AddDays(-15),
        deliveredAt = now.AddDays(-14).AddHours(9)
      }, tx);

    await connection.ExecuteAsync(
      """
      INSERT INTO dbo.DeliveryStatusHistories (DeliveryId, Status, Note, ChangedAt)
      VALUES (@delivery1Id, 4, 'Delivered to customer', @at)
      """,
      new { delivery1Id, at = now.AddDays(-14).AddHours(9) }, tx);

    await connection.ExecuteAsync(
      """
      INSERT INTO dbo.ProductReviews (ProductId, UserId, OrderId, Rating, Comment, Status, CreatedAt)
      VALUES (@productId, @userId, @orderId, 5, @comment, 2, @createdAt)
      """,
      new
      {
        productId = honeyProductId,
        userId = priyaId,
        orderId = order1Id,
        comment = "Pure and natural honey, great taste and aroma.",
        createdAt = now.AddDays(-13)
      }, tx);

    await connection.ExecuteAsync(
      """
      INSERT INTO dbo.ProductReviews (ProductId, UserId, OrderId, Rating, Comment, Status, CreatedAt)
      VALUES (@productId, @userId, @orderId, 4, @comment, 1, @createdAt)
      """,
      new
      {
        productId = nallennaiProductId,
        userId = priyaId,
        orderId = order1Id,
        comment = "Aromatic chekku oil, great for daily cooking.",
        createdAt = now.AddDays(-11)
      }, tx);

    await connection.ExecuteAsync(
      """
      INSERT INTO dbo.ContactEnquiries (Name, Phone, Email, Message, Status, CreatedAt)
      VALUES ('Divya S', '9845098450', 'divya@example.com',
          'Do you deliver 5L cans to Chennai? I run a small bakery.', 1, @createdAt)
      """,
      new { createdAt = now.AddDays(-2) }, tx);

    await connection.ExecuteAsync(
      "INSERT INTO dbo.WishlistItems (UserId, ProductId, CreatedAt) VALUES (@userId, @productId, @createdAt)",
      new { userId = priyaId, productId = honeyProductId, createdAt = now }, tx);

    await connection.ExecuteAsync(
      "INSERT INTO dbo.StockTransactions (ProductVariantId, Type, Quantity, BalanceAfter, Reference, Reason, UserId, CreatedAt) VALUES (@variantId, 1, 1, 1, 'seed', 'Seed marker', @userId, @createdAt)",
      new { variantId = skus["KVN-NALL-250"], userId = adminId, createdAt = now }, tx);

    await tx.CommitAsync();
  }
}
