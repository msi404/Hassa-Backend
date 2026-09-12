using Hassa_Backend.Data;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Helpers;

/// <summary>
/// Fills every domain table with a coherent demo dataset for local development.
/// Each step is idempotent: it returns the existing rows when the table is already
/// populated, so restarting the app never duplicates data.
/// Not for production - wire it up behind an environment check.
/// </summary>
public class DemoDataSeeder
{
    private const string DemoPassword = "Demo@1234";

    private readonly AppData _context;
    private readonly UserManager<User> _userManager;

    public DemoDataSeeder(AppData context, UserManager<User> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task SeedAsync()
    {
        var platformTypes = await SeedPlatformTypesAsync();
        await SeedBannersAsync();
        var cardsRegions = await SeedCardsRegionsAsync();
        var brands = await SeedBrandsAsync();
        var platforms = await SeedPlatformsAsync(platformTypes);
        var products = await SeedProductsAsync(brands, platforms, cardsRegions);

        await SeedPromotionsAsync();
        await SeedOffersAsync(products);

        var customers = await SeedCustomersAsync();
        await SeedClientAddressesAsync(customers);
        await SeedOrdersAsync(customers, products);
    }

    private async Task SeedBannersAsync()
    {
        if (await _context.Banners.AnyAsync())
            return;

        _context.Banners.AddRange(
            new Banner
            {
                Title = "عروض البطاقات الرقمية",
                TitleEn = "Digital Card Offers",
                Description = "اكتشف أحدث عروض البطاقات الرقمية.",
                DescriptionEn = "Discover the latest digital card offers.",
                ImagePath = "/images/banners/cards.png",
                Location = BannerLocation.Card
            },
            new Banner
            {
                Title = "أحدث الأجهزة",
                TitleEn = "Latest Devices",
                Description = "تصفح أحدث الأجهزة المتوفرة في المتجر.",
                DescriptionEn = "Browse the latest devices available in the store.",
                ImagePath = "/images/banners/devices.png",
                Location = BannerLocation.Devices
            });

        await _context.SaveChangesAsync();
    }

    private async Task<List<PlatformType>> SeedPlatformTypesAsync()
    {
        var existing = await _context.PlatformTypes.ToListAsync();
        if (existing.Count > 0)
            return existing;

        var platformTypes = new List<PlatformType>
        {
            new()
            {
                Name = "الشحن المباشر",
                NameEn = "Direct Top-up",
                ImagePath = "/images/platform-types/direct-top-up.png"
            },
            new()
            {
                Name = "البطاقات الرقمية",
                NameEn = "Digital Cards",
                ImagePath = "/images/platform-types/digital-cards.png"
            }
        };

        _context.PlatformTypes.AddRange(platformTypes);
        await _context.SaveChangesAsync();
        return platformTypes;
    }

    private async Task<List<CardsRegion>> SeedCardsRegionsAsync()
    {
        var existing = await _context.Set<CardsRegion>().ToListAsync();
        if (existing.Count > 0)
            return existing;

        var regions = new List<CardsRegion>
        {
            new() { Name = "عالمي", NameEn = "Global", ImagePath = "/images/regions/global.png" },
            new() { Name = "الشرق الأوسط", NameEn = "Middle East", ImagePath = "/images/regions/mena.png" },
            new() { Name = "الولايات المتحدة", NameEn = "United States", ImagePath = "/images/regions/us.png" }
        };

        _context.AddRange(regions);
        await _context.SaveChangesAsync();
        return regions;
    }

    private async Task<List<Brand>> SeedBrandsAsync()
    {
        var existing = await _context.Set<Brand>().ToListAsync();
        if (existing.Count > 0)
            return existing;

        var brands = new List<Brand>
        {
            new() { Title = "تنسنت", TitleEn = "Tencent", ImagePath = "/images/brands/tencent.png" },
            new() { Title = "غارينا", TitleEn = "Garena", ImagePath = "/images/brands/garena.png" },
            new() { Title = "فالف", TitleEn = "Valve", ImagePath = "/images/brands/valve.png" },
            new() { Title = "أبل", TitleEn = "Apple", ImagePath = "/images/brands/apple.png" },
            new() { Title = "جوجل", TitleEn = "Google", ImagePath = "/images/brands/google.png" },
            new() { Title = "نتفلكس", TitleEn = "Netflix", ImagePath = "/images/brands/netflix.png" }
        };

        _context.AddRange(brands);
        await _context.SaveChangesAsync();
        return brands;
    }

    /// Platforms are hierarchical: three top-level categories, each with children.
    private async Task<List<Platform>> SeedPlatformsAsync(List<PlatformType> platformTypes)
    {
        var directTopUpTypeId = platformTypes.FirstOrDefault(type => type.NameEn == "Direct Top-up")?.Id;
        var digitalCardsTypeId = platformTypes.FirstOrDefault(type => type.NameEn == "Digital Cards")?.Id;

        var existing = await _context.Set<Platform>().ToListAsync();
        if (existing.Count > 0)
        {
            var existingGames = existing.FirstOrDefault(platform => platform.NameEn == "Games");
            var existingSubscriptions = existing.FirstOrDefault(platform => platform.NameEn == "Subscriptions");
            var existingStores = existing.FirstOrDefault(platform => platform.NameEn == "Stores");

            if (existingGames is not null && existingGames.PlatformTypeId is null)
                existingGames.PlatformTypeId = directTopUpTypeId;
            if (existingSubscriptions is not null && existingSubscriptions.PlatformTypeId is null)
                existingSubscriptions.PlatformTypeId = digitalCardsTypeId;
            if (existingStores is not null && existingStores.PlatformTypeId is null)
                existingStores.PlatformTypeId = digitalCardsTypeId;

            await _context.SaveChangesAsync();
            return existing;
        }

        var games = new Platform { Name = "الألعاب", NameEn = "Games", ImagePath = "/images/platforms/games.png", Color1 = "#7C3AED", Color2 = "#4C1D95", PlatformTypeId = directTopUpTypeId };
        var subscriptions = new Platform { Name = "الاشتراكات", NameEn = "Subscriptions", ImagePath = "/images/platforms/subs.png", Color1 = "#0EA5E9", Color2 = "#075985", PlatformTypeId = digitalCardsTypeId };
        var stores = new Platform { Name = "المتاجر", NameEn = "Stores", ImagePath = "/images/platforms/stores.png", Color1 = "#F59E0B", Color2 = "#B45309", PlatformTypeId = digitalCardsTypeId };

        _context.AddRange(games, subscriptions, stores);
        await _context.SaveChangesAsync();

        var children = new List<Platform>
        {
            new() { Name = "ببجي موبايل", NameEn = "PUBG Mobile", ImagePath = "/images/platforms/pubg.png", PlatformParantId = games.Id, PlatformApiId = "pubg-mobile" },
            new() { Name = "فري فاير", NameEn = "Free Fire", ImagePath = "/images/platforms/freefire.png", PlatformParantId = games.Id, PlatformApiId = "free-fire" },
            new() { Name = "جواكر", NameEn = "Jawaker", ImagePath = "/images/platforms/jawaker.png", PlatformParantId = games.Id, PlatformApiId = "jawaker" },
            new() { Name = "نتفلكس", NameEn = "Netflix", ImagePath = "/images/platforms/netflix.png", PlatformParantId = subscriptions.Id, PlatformApiId = "netflix" },
            new() { Name = "شاهد", NameEn = "Shahid", ImagePath = "/images/platforms/shahid.png", PlatformParantId = subscriptions.Id, PlatformApiId = "shahid" },
            new() { Name = "ستيم", NameEn = "Steam", ImagePath = "/images/platforms/steam.png", PlatformParantId = stores.Id, PlatformApiId = "steam" },
            new() { Name = "جوجل بلاي", NameEn = "Google Play", ImagePath = "/images/platforms/googleplay.png", PlatformParantId = stores.Id, PlatformApiId = "google-play" },
            new() { Name = "آيتونز", NameEn = "iTunes", ImagePath = "/images/platforms/itunes.png", PlatformParantId = stores.Id, PlatformApiId = "itunes" }
        };

        _context.AddRange(children);
        await _context.SaveChangesAsync();

        return await _context.Set<Platform>().ToListAsync();
    }

    private async Task<List<Product>> SeedProductsAsync(
        List<Brand> brands,
        List<Platform> platforms,
        List<CardsRegion> cardsRegions)
    {
        var existing = await _context.Set<Product>().ToListAsync();
        if (existing.Count > 0)
        {
            await DisableLegacyNojoomDemoProductsAsync(existing);
            return existing;
        }

        Guid Brand(string titleEn) => brands.First(b => b.TitleEn == titleEn).Id;
        Guid Platform(string nameEn) => platforms.First(p => p.NameEn == nameEn).Id;
        Guid Region(string nameEn) => cardsRegions.First(r => r.NameEn == nameEn).Id;

        var products = new List<Product>
        {
            new()
            {
                Title = "ببجي 60 شدة", TitleEn = "PUBG 60 UC",
                Description = "شحن 60 شدة لببجي موبايل", DescriptionEn = "60 UC top-up for PUBG Mobile",
                Instructions = "أدخل رقم اللاعب", InstructionsEn = "Enter your player ID",
                ApiProductId = 1001, IsPublished = false, OutOfStock = true, OrderIndex = 1,
                Source = ProductSource.Nojoom, ProductType = ProductType.Card, IsKey = false,
                Currency = "IQD", Price = 1500m, DiscountAmount = 0m, TaxAmount = 0m, CartLimit = 10m,
                ImagePath = "/images/products/pubg-60.png",
                BrandId = Brand("Tencent"), PlatformId = Platform("PUBG Mobile"),
                CardsRegionId = Region("Global"), CardActualPrice = 0.99m, CardCurrency = "USD"
            },
            new()
            {
                Title = "ببجي 325 شدة", TitleEn = "PUBG 325 UC",
                Description = "شحن 325 شدة لببجي موبايل", DescriptionEn = "325 UC top-up for PUBG Mobile",
                Instructions = "أدخل رقم اللاعب", InstructionsEn = "Enter your player ID",
                ApiProductId = 1002, IsPublished = false, OutOfStock = true, OrderIndex = 2,
                Source = ProductSource.Nojoom, ProductType = ProductType.Card, IsKey = false,
                Currency = "IQD", Price = 7000m, DiscountAmount = 500m, TaxAmount = 0m, CartLimit = 10m,
                ImagePath = "/images/products/pubg-325.png",
                BrandId = Brand("Tencent"), PlatformId = Platform("PUBG Mobile"),
                CardsRegionId = Region("Global"), CardActualPrice = 4.99m, CardCurrency = "USD"
            },
            new()
            {
                Title = "فري فاير 100 جوهرة", TitleEn = "Free Fire 100 Diamonds",
                Description = "شحن 100 جوهرة لفري فاير", DescriptionEn = "100 diamonds for Free Fire",
                Instructions = "أدخل رقم اللاعب", InstructionsEn = "Enter your player ID",
                ApiProductId = 1003, IsPublished = true, OrderIndex = 3,
                Source = ProductSource.LikeCard, ProductType = ProductType.Card, IsKey = false,
                Currency = "IQD", Price = 2000m, DiscountAmount = 0m, TaxAmount = 0m, CartLimit = 15m,
                ImagePath = "/images/products/ff-100.png",
                BrandId = Brand("Garena"), PlatformId = Platform("Free Fire"),
                CardsRegionId = Region("Middle East"), CardActualPrice = 1.20m, CardCurrency = "USD"
            },
            new()
            {
                Title = "جواكر 10000 توكن", TitleEn = "Jawaker 10000 Tokens",
                Description = "شحن توكنات جواكر", DescriptionEn = "Jawaker token top-up",
                Instructions = "أدخل اسم المستخدم", InstructionsEn = "Enter your username",
                ApiProductId = 1004, IsPublished = true, OrderIndex = 4,
                Source = ProductSource.LikeCard, ProductType = ProductType.Card, IsKey = false,
                Currency = "IQD", Price = 4500m, DiscountAmount = 0m, TaxAmount = 0m, CartLimit = 20m,
                ImagePath = "/images/products/jawaker-10k.png",
                BrandId = Brand("Garena"), PlatformId = Platform("Jawaker"),
                CardsRegionId = Region("Middle East")
            },
            new()
            {
                Title = "ستيم 10 دولار", TitleEn = "Steam Wallet $10",
                Description = "بطاقة محفظة ستيم", DescriptionEn = "Steam wallet gift card",
                Instructions = "استخدم الكود في متجر ستيم", InstructionsEn = "Redeem the code in Steam",
                ApiProductId = 2001, IsPublished = true, OrderIndex = 5,
                Source = ProductSource.LikeCard, ProductType = ProductType.CardPremium, IsKey = true,
                Currency = "IQD", Price = 15000m, DiscountAmount = 1000m, TaxAmount = 0m, CartLimit = 5m,
                ImagePath = "/images/products/steam-10.png",
                BrandId = Brand("Valve"), PlatformId = Platform("Steam"),
                CardsRegionId = Region("United States"), CardActualPrice = 10m, CardCurrency = "USD"
            },
            new()
            {
                Title = "جوجل بلاي 25 دولار", TitleEn = "Google Play $25",
                Description = "بطاقة جوجل بلاي", DescriptionEn = "Google Play gift card",
                Instructions = "استخدم الكود في متجر جوجل بلاي", InstructionsEn = "Redeem in Google Play store",
                ApiProductId = 2002, IsPublished = true, OrderIndex = 6,
                Source = ProductSource.LikeCard, ProductType = ProductType.CardPremium, IsKey = true,
                Currency = "IQD", Price = 37000m, DiscountAmount = 0m, TaxAmount = 0m, CartLimit = 5m,
                ImagePath = "/images/products/gplay-25.png",
                BrandId = Brand("Google"), PlatformId = Platform("Google Play"),
                CardsRegionId = Region("United States"), CardActualPrice = 25m, CardCurrency = "USD"
            },
            new()
            {
                Title = "آيتونز 50 دولار", TitleEn = "iTunes $50",
                Description = "بطاقة آيتونز", DescriptionEn = "iTunes gift card",
                Instructions = "استخدم الكود في آب ستور", InstructionsEn = "Redeem in the App Store",
                ApiProductId = 2003, IsPublished = false, OutOfStock = true, OrderIndex = 7,
                Source = ProductSource.LikeCard, ProductType = ProductType.CardPremium, IsKey = true,
                Currency = "IQD", Price = 73000m, DiscountAmount = 0m, TaxAmount = 0m, CartLimit = 3m,
                ImagePath = "/images/products/itunes-50.png",
                BrandId = Brand("Apple"), PlatformId = Platform("iTunes"),
                CardsRegionId = Region("United States"), CardActualPrice = 50m, CardCurrency = "USD"
            },
            new()
            {
                Title = "اشتراك نتفلكس شهر", TitleEn = "Netflix 1 Month",
                Description = "اشتراك نتفلكس لمدة شهر", DescriptionEn = "One month Netflix subscription",
                Instructions = "سيتم إرسال بيانات الحساب", InstructionsEn = "Account details will be sent to you",
                ApiProductId = 3001, IsPublished = false, OutOfStock = true, OrderIndex = 8,
                Source = ProductSource.Nojoom, ProductType = ProductType.Subscription, IsSubscription = true, IsKey = false,
                Currency = "IQD", Price = 18000m, DiscountAmount = 0m, TaxAmount = 1000m, CartLimit = 2m,
                ImagePath = "/images/products/netflix-1m.png",
                BrandId = Brand("Netflix"), PlatformId = Platform("Netflix"),
                CardsRegionId = Region("Middle East")
            }
        };

        _context.AddRange(products);
        await _context.SaveChangesAsync();
        return products;
    }

    private async Task DisableLegacyNojoomDemoProductsAsync(List<Product> products)
    {
        // These records were old UI fixtures, not real Nojoom catalog products. Keep the
        // rows for existing order references, but prevent them from being sold or reserved.
        var legacyProducts = products.Where(product =>
            product.Source == ProductSource.Nojoom
            && ((product.ApiProductId == 1001 && product.TitleEn == "PUBG 60 UC")
                || (product.ApiProductId == 1002 && product.TitleEn == "PUBG 325 UC")
                || (product.ApiProductId == 3001 && product.TitleEn == "Netflix 1 Month")))
            .ToList();

        var changed = false;
        foreach (var product in legacyProducts)
        {
            if (!product.IsPublished && product.OutOfStock)
                continue;

            product.IsPublished = false;
            product.OutOfStock = true;
            product.UpdatedAt = DateTime.UtcNow;
            changed = true;
        }

        if (changed)
            await _context.SaveChangesAsync();
    }

    private async Task SeedPromotionsAsync()
    {
        if (await _context.Set<Promotion>().AnyAsync())
            return;

        var now = DateTime.UtcNow;
        _context.AddRange(
            CreatePromotion("WELCOME10", DiscountType.Percentage, 10m),
            CreatePromotion("HASSA5000", DiscountType.Fixed, 5000m),
            CreatePromotion("EID2026", DiscountType.Percentage, 15m));

        await _context.SaveChangesAsync();

        Promotion CreatePromotion(string code, DiscountType type, decimal amount) => new()
        {
            PromoCode = code,
            DiscountType = type,
            DiscountAmount = amount,
            StartAt = now.AddDays(-1),
            EndAt = now.AddYears(1),
            Active = true,
            Context = new PromotionContext
            {
                Context = PromotionContextType.Product,
                ContextIds = [],
                PhoneNumbers = []
            }
        };
    }

    private async Task SeedOffersAsync(List<Product> products)
    {
        if (await _context.Set<Offer>().AnyAsync())
            return;

        var now = DateTime.UtcNow;

        var gamingOffer = new Offer
        {
            Title = "عروض الألعاب", Description = "خصومات على شحن الألعاب",
            ImagePath = "/images/offers/gaming.png",
            DiscountPrice = 8000m, IsActive = true,
            StartDate = now.AddDays(-7), EndDate = now.AddDays(21),
            Items = products
                .Where(p => p.ApiProductId is 1001 or 1002 or 1003)
                .Select((p, i) => new OfferItem { ProductId = p.Id, DisplayOrder = i + 1 })
                .ToList()
        };

        var storeOffer = new Offer
        {
            Title = "عروض البطاقات", Description = "بطاقات المتاجر بأسعار مخفضة",
            ImagePath = "/images/offers/stores.png",
            DiscountPrice = 14000m, IsActive = true,
            StartDate = now.AddDays(-2), EndDate = now.AddDays(14),
            Items = products
                .Where(p => p.ApiProductId is 2001 or 2002)
                .Select((p, i) => new OfferItem { ProductId = p.Id, DisplayOrder = i + 1 })
                .ToList()
        };

        // Expired, to exercise date filtering.
        var pastOffer = new Offer
        {
            Title = "عرض منتهي", Description = "عرض قديم لأغراض الاختبار",
            DiscountPrice = 5000m, IsActive = false,
            StartDate = now.AddDays(-60), EndDate = now.AddDays(-30),
            Items = products
                .Where(p => p.ApiProductId == 3001)
                .Select((p, i) => new OfferItem { ProductId = p.Id, DisplayOrder = i + 1 })
                .ToList()
        };

        _context.AddRange(gamingOffer, storeOffer, pastOffer);
        await _context.SaveChangesAsync();
    }

    private async Task<List<User>> SeedCustomersAsync()
    {
        var demoUsers = new[]
        {
            (Email: "ahmed@hassa.test", Name: "أحمد علي", Phone: "07701234567", State: UserState.Active),
            (Email: "sara@hassa.test", Name: "سارة حسن", Phone: "07712345678", State: UserState.Active),
            (Email: "omar@hassa.test", Name: "عمر كريم", Phone: "07723456789", State: UserState.InActive)
        };

        var users = new List<User>();

        foreach (var demo in demoUsers)
        {
            var user = await _userManager.FindByEmailAsync(demo.Email);
            if (user is null)
            {
                user = new User
                {
                    UserName = demo.Email,
                    Email = demo.Email,
                    FullName = demo.Name,
                    PhoneNumber = demo.Phone,
                    State = demo.State,
                    EmailConfirmed = true,
                    PhoneNumberConfirmed = true
                };

                var result = await _userManager.CreateAsync(user, DemoPassword);
                if (!result.Succeeded)
                {
                    var errors = string.Join("; ", result.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Failed to create demo user '{demo.Email}': {errors}");
                }

                await _userManager.AddToRoleAsync(user, Roles.User);
            }

            users.Add(user);
        }

        return users;
    }

    private async Task SeedClientAddressesAsync(List<User> customers)
    {
        if (await _context.Set<ClientAddress>().AnyAsync())
            return;

        // Regions come from DomainSeeder; skip if it has not run.
        var regions = await _context.Set<Region>().OrderBy(r => r.Code).ToListAsync();
        if (regions.Count == 0)
            return;

        var addresses = new List<ClientAddress>
        {
            new()
            {
                UserId = customers[0].Id, RegionId = regions[0].Id,
                SeconderyPhone = "07801112233",
                AdressText = "بغداد - الكرخ - شارع الأمير",
                AddressPoint = "33.3152,44.3661",
                ReceiveTime = new TimeOnly(18, 0),
                Lat = 33.3152m, Lng = 44.3661m
            },
            new()
            {
                UserId = customers[1].Id, RegionId = regions[Math.Min(1, regions.Count - 1)].Id,
                SeconderyPhone = "07802223344",
                AdressText = "بغداد - الرصافة - شارع فلسطين",
                AddressPoint = "33.3406,44.4009",
                ReceiveTime = new TimeOnly(12, 30),
                Lat = 33.3406m, Lng = 44.4009m
            },
            new()
            {
                UserId = customers[2].Id, RegionId = regions[^1].Id,
                SeconderyPhone = "07803334455",
                AdressText = "البصرة - المعقل - قرب الكورنيش",
                AddressPoint = "30.5258,47.7735",
                ReceiveTime = new TimeOnly(9, 15),
                Lat = 30.5258m, Lng = 47.7735m
            }
        };

        _context.AddRange(addresses);
        await _context.SaveChangesAsync();
    }

    /// Builds four orders covering the states the dashboard needs to render:
    /// pending/unpaid, paid + card issued, delivered, and refunded.
    private async Task SeedOrdersAsync(List<User> customers, List<Product> products)
    {
        if (await _context.Set<Order>().AnyAsync())
            return;

        var promotion = await _context.Set<Promotion>().FirstOrDefaultAsync(p => p.PromoCode == "WELCOME10");

        var pubg60 = products.First(p => p.ApiProductId == 1001);
        var pubg325 = products.First(p => p.ApiProductId == 1002);
        var freeFire = products.First(p => p.ApiProductId == 1003);
        var steam = products.First(p => p.ApiProductId == 2001);
        var netflix = products.First(p => p.ApiProductId == 3001);

        // 1. Pending, unpaid.
        var pending = NewOrder(customers[0], OrderStatus.Pending, PaymentStatus.Pending, "طلب قيد الانتظار");
        pending.AddOrIncrementItem(pubg60, 2);
        pending.AddOrIncrementItem(freeFire, 1);

        // 2. Paid and confirmed, with a promotion applied.
        var paid = NewOrder(customers[1], OrderStatus.Confirmed, PaymentStatus.Paid, "تم الدفع بنجاح");
        paid.PromotionId = promotion?.Id;
        paid.AddOrIncrementItem(pubg325, 1);
        paid.AddOrIncrementItem(steam, 1);

        // 3. Delivered subscription order.
        var delivered = NewOrder(customers[2], OrderStatus.Delivered, PaymentStatus.Paid, "تم التسليم");
        delivered.AddOrIncrementItem(netflix, 1);

        // 4. Refunded.
        var refunded = NewOrder(customers[0], OrderStatus.Refunded, PaymentStatus.Refunded, "تم استرجاع المبلغ");
        refunded.AddOrIncrementItem(pubg60, 1);

        _context.AddRange(pending, paid, delivered, refunded);
        await _context.SaveChangesAsync();

        // Delivery is attached after the orders exist so the FK is resolvable.
        var delivery = new Delivery
        {
            Status = DeliveryStatus.Delivered,
            Provider = "Hassa Internal",
            ExternalReference = "DLV-2026-0001",
            Notes = "تم التسليم عبر البريد الإلكتروني",
            DispatchedAt = DateTime.UtcNow.AddDays(-3),
            DeliveredAt = DateTime.UtcNow.AddDays(-3).AddHours(2)
        };

        var pendingDelivery = new Delivery
        {
            Status = DeliveryStatus.Pending,
            Provider = "Hassa Internal",
            Notes = "بانتظار تأكيد الدفع"
        };

        _context.AddRange(delivery, pendingDelivery);
        await _context.SaveChangesAsync();

        delivered.DeliveryId = delivery.Id;
        pending.DeliveryId = pendingDelivery.Id;

        // Payments reference the order, and the order points back at its payment,
        // so they are saved in separate rounds to keep the FKs resolvable.
        var paidPayment = NewPayment(paid, PaymentProvider.Tabadul, PaymentStatus.Paid, "a2565183-fa21-4b8b-84dc-15b34933424d");
        var deliveredPayment = NewPayment(delivered, PaymentProvider.ZainCash, PaymentStatus.Paid, "5f2b9c14e7a84d0193bb27c6");
        var refundedPayment = NewPayment(refunded, PaymentProvider.QiCard, PaymentStatus.Refunded, "QI-PAY-99120");

        _context.AddRange(paidPayment, deliveredPayment, refundedPayment);
        await _context.SaveChangesAsync();

        paid.PaymentId = paidPayment.Id;
        delivered.PaymentId = deliveredPayment.Id;
        refunded.PaymentId = refundedPayment.Id;

        _context.AddRange(
            NewTransaction(paid, "Tabadul", paidPayment.ProviderReference, PaymentTransactionStatus.Succeeded),
            NewTransaction(delivered, "ZainCash", deliveredPayment.ProviderReference, PaymentTransactionStatus.Succeeded),
            NewTransaction(refunded, "QiCard", refundedPayment.ProviderReference, PaymentTransactionStatus.Refunded),
            NewTransaction(pending, "Tabadul", string.Empty, PaymentTransactionStatus.Initiated));

        await _context.SaveChangesAsync();

        await SeedCardIssuancesAsync(paid, steam);
    }

    private async Task SeedCardIssuancesAsync(Order paidOrder, Product keyProduct)
    {
        if (await _context.Set<CardIssuance>().AnyAsync())
            return;

        var item = paidOrder.OrderItems.FirstOrDefault(i => i.ProductId == keyProduct.Id);
        if (item is null)
            return;

        _context.Add(new CardIssuance
        {
            OrderId = paidOrder.Id,
            OrderItemId = item.Id,
            ProductId = keyProduct.Id,
            ApiProductId = keyProduct.ApiProductId,
            Source = ProductSource.LikeCard,
            BulkOrderId = "BULK-2026-0001",
            ReferenceId = "REF-2026-0001",
            EncryptedSerial = "ZW5jcnlwdGVkLXNlcmlhbC1kZW1v",
            SerialCode = "STEAM-DEMO-1234-5678",
            ValidTo = DateTime.UtcNow.AddYears(1).ToString("yyyy-MM-dd"),
            Status = CardIssuanceStatus.Issued
        });

        await _context.SaveChangesAsync();
    }

    private static Order NewOrder(User user, OrderStatus status, PaymentStatus paymentStatus, string comments) => new()
    {
        OrderNumber = Order.GenerateNumber(),
        UserId = user.Id,
        Status = status,
        PaymentStatus = paymentStatus,
        Currency = "IQD",
        Comments = comments
    };

    private static Payment NewPayment(Order order, PaymentProvider provider, PaymentStatus status, string providerReference) => new()
    {
        OrderId = order.Id,
        PaymentType = PaymentType.CreditCard,
        PaymentStatus = status,
        Provider = provider,
        Amount = order.TotalAmount,
        Currency = "IQD",
        ProviderReference = providerReference,
        Gateway = provider.ToString(),
        PaymentId = providerReference,
        RedirectUrl = string.Empty,
        GatewayResponse = "{\"errorCode\":\"0\",\"errorMessage\":\"Success\"}"
    };

    private static PaymentTransaction NewTransaction(Order order, string provider, string? providerReference, PaymentTransactionStatus status) => new()
    {
        OrderId = order.Id,
        Provider = provider,
        TransactionId = string.IsNullOrWhiteSpace(providerReference) ? order.Id.ToString() : providerReference,
        ProviderReference = providerReference,
        Status = status,
        Amount = order.TotalAmount,
        Currency = "IQD",
        RequestPayload = "{\"orderNumber\":\"" + order.OrderNumber + "\"}",
        ResponsePayload = "{\"OrderStatus\":2,\"ErrorCode\":\"0\"}"
    };
}
