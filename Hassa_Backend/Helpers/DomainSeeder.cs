using Hassa_Backend.Data;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Helpers;

public class DomainSeeder
{
    private readonly AppData _context;

    public DomainSeeder(AppData context) => _context = context;

    public async Task SeedAsync()
    {
        var brands = await SeedBrandsAsync();
        var platforms = await SeedPlatformsAsync();
        var cardRegions = await SeedCardRegionsAsync();
        await SeedPromotionsAsync();
        await SeedProductsAsync(brands, platforms, cardRegions);
        await SeedLocationsAsync();
        await SeedSampleOrderAsync();
    }

    private async Task<List<Brand>> SeedBrandsAsync()
    {
        if (!await _context.Set<Brand>().AnyAsync())
        {
            _context.AddRange(
                new Brand { Title = "ستيم", TitleEn = "Steam", ImagePath = "/images/brands/steam.png" },
                new Brand { Title = "بلايستيشن", TitleEn = "PlayStation Network", ImagePath = "/images/brands/psn.png" },
                new Brand { Title = "آيتونز", TitleEn = "iTunes", ImagePath = "/images/brands/itunes.png" },
                new Brand { Title = "جوجل بلاي", TitleEn = "Google Play", ImagePath = "/images/brands/googleplay.png" },
                new Brand { Title = "إكس بوكس", TitleEn = "Xbox", ImagePath = "/images/brands/xbox.png" });
            await _context.SaveChangesAsync();
        }

        return await _context.Set<Brand>().ToListAsync();
    }

    private async Task<List<Platform>> SeedPlatformsAsync()
    {
        if (!await _context.Set<Platform>().AnyAsync())
        {
            _context.AddRange(
                new Platform { Name = "الحاسب", NameEn = "PC", ImagePath = "/images/platforms/pc.png" },
                new Platform { Name = "بلايستيشن", NameEn = "PlayStation", ImagePath = "/images/platforms/playstation.png" },
                new Platform { Name = "إكس بوكس", NameEn = "Xbox", ImagePath = "/images/platforms/xbox.png" },
                new Platform { Name = "الجوال", NameEn = "Mobile", ImagePath = "/images/platforms/mobile.png" });
            await _context.SaveChangesAsync();
        }

        return await _context.Set<Platform>().ToListAsync();
    }

    private async Task<List<CardsRegion>> SeedCardRegionsAsync()
    {
        if (!await _context.Set<CardsRegion>().AnyAsync())
        {
            _context.AddRange(
                new CardsRegion { Name = "أمريكا", NameEn = "United States", ImagePath = "/images/regions/us.png" },
                new CardsRegion { Name = "أوروبا", NameEn = "Europe", ImagePath = "/images/regions/eu.png" },
                new CardsRegion { Name = "السعودية", NameEn = "Saudi Arabia", ImagePath = "/images/regions/ksa.png" },
                new CardsRegion { Name = "عالمي", NameEn = "Global", ImagePath = "/images/regions/global.png" });
            await _context.SaveChangesAsync();
        }

        return await _context.Set<CardsRegion>().ToListAsync();
    }

    private async Task SeedPromotionsAsync()
    {
        if (await _context.Set<Promotion>().AnyAsync())
            return;

        _context.AddRange(
            new Promotion { PromoCode = "WELCOME10", DiscountType = DiscountType.Percentage, DiscountAmount = 10 },
            new Promotion { PromoCode = "FLAT5000", DiscountType = DiscountType.Fixed, DiscountAmount = 5_000 },
            new Promotion { PromoCode = "GAMER15", DiscountType = DiscountType.Percentage, DiscountAmount = 15 });
        await _context.SaveChangesAsync();
    }

    private async Task SeedProductsAsync(List<Brand> brands, List<Platform> platforms, List<CardsRegion> cardRegions)
    {
        if (await _context.Set<Product>().AnyAsync())
            return;

        Brand? Brand(string en) => brands.FirstOrDefault(b => b.TitleEn == en);
        Platform? Platform(string en) => platforms.FirstOrDefault(p => p.NameEn == en);
        CardsRegion? Region(string en) => cardRegions.FirstOrDefault(r => r.NameEn == en);

        var specs = new (string Title, string TitleEn, string Desc, string DescEn, int ApiId, int Order,
            ProductSource Source, ProductType Type, bool Published, bool OutOfStock, decimal CartLimit,
            string Brand, string Platform, string CardRegion,
            decimal Total, decimal Sub, decimal Discount, decimal Installment)[]
        {
            ("بطاقة ستيم 10$", "Steam Wallet $10", "رصيد محفظة ستيم بقيمة 10 دولار", "Steam wallet credit worth $10",
                1001, 1, ProductSource.Local, ProductType.Card, true, false, 5, "Steam", "PC", "United States", 14_000, 14_000, 0, 0),
            ("بطاقة ستيم 20$", "Steam Wallet $20", "رصيد محفظة ستيم بقيمة 20 دولار", "Steam wallet credit worth $20",
                1002, 2, ProductSource.Local, ProductType.Card, true, false, 5, "Steam", "PC", "United States", 28_000, 28_000, 0, 0),
            ("بطاقة بلايستيشن 25$", "PSN Card $25", "رصيد بلايستيشن ستور بقيمة 25 دولار", "PlayStation Store credit worth $25",
                2001, 3, ProductSource.LikeCard, ProductType.CardPremium, true, false, 3, "PlayStation Network", "PlayStation", "United States", 35_000, 37_000, 2_000, 0),
            ("بطاقة آيتونز 15$", "iTunes Card $15", "رصيد آيتونز بقيمة 15 دولار", "iTunes credit worth $15",
                3001, 4, ProductSource.Nojoom, ProductType.Card, true, false, 10, "iTunes", "Mobile", "United States", 21_000, 21_000, 0, 0),
            ("بطاقة جوجل بلاي 10$", "Google Play $10", "رصيد جوجل بلاي بقيمة 10 دولار", "Google Play credit worth $10",
                4001, 5, ProductSource.LikeCard, ProductType.Card, true, false, 10, "Google Play", "Mobile", "Saudi Arabia", 14_500, 14_500, 0, 0),
            ("اشتراك اكس بوكس جيم باس 3 أشهر", "Xbox Game Pass 3 Months", "اشتراك اكس بوكس جيم باس لمدة 3 أشهر", "Xbox Game Pass subscription for 3 months",
                5001, 6, ProductSource.Local, ProductType.DevicePremium, false, true, 2, "Xbox", "Xbox", "Europe", 45_000, 45_000, 0, 15_000)
        };

        var products = new List<Product>();
        foreach (var s in specs)
        {
            var brand = Brand(s.Brand);
            var platform = Platform(s.Platform);
            var region = Region(s.CardRegion);
            if (brand is null || platform is null || region is null)
                continue;

            products.Add(new Product
            {
                Title = s.Title,
                TitleEn = s.TitleEn,
                Description = s.Desc,
                DescriptionEn = s.DescEn,
                Instructions = "استبدل الكود من المتجر",
                InstructionsEn = "Redeem the code in the store",
                ApiProductId = s.ApiId,
                IsPublished = s.Published,
                OutOfStock = s.OutOfStock,
                OrderIndex = s.Order,
                Source = s.Source,
                IsKey = s.Type is ProductType.Card or ProductType.CardPremium,
                ProductType = s.Type,
                CartLimit = s.CartLimit,
                ImagePath = $"/images/products/{s.TitleEn.Replace(' ', '-').ToLowerInvariant()}.png",
                Brand = brand,
                Platform = platform,
                CardsRegion = region,
                Pricing = new Pricing
                {
                    TotalPrice = s.Total,
                    SubTotal = s.Sub,
                    ShippingCost = 0,
                    DiscountAmount = s.Discount,
                    InstallmentPrice = s.Installment
                }
            });
        }

        if (products.Count == 0)
            return;

        _context.AddRange(products);
        await _context.SaveChangesAsync();
    }

    private async Task SeedLocationsAsync()
    {
        if (await _context.Set<Province>().AnyAsync())
            return;

        var baghdad = new Province
        {
            Name = "بغداد",
            Regions = new List<Region>
            {
                new() { Name = "الكرخ", NameEn = "Karkh", Code = "BG-01", ImagePath = "/images/regions/karkh.png" },
                new() { Name = "الرصافة", NameEn = "Rusafa", Code = "BG-02", ImagePath = "/images/regions/rusafa.png" },
                new() { Name = "الكاظمية", NameEn = "Kadhimiya", Code = "BG-03", ImagePath = "/images/regions/kadhimiya.png" }
            }
        };

        var basra = new Province
        {
            Name = "البصرة",
            Regions = new List<Region>
            {
                new() { Name = "المعقل", NameEn = "Maqal", Code = "BS-01", ImagePath = "/images/regions/maqal.png" },
                new() { Name = "الجبيلة", NameEn = "Jubaila", Code = "BS-02", ImagePath = "/images/regions/jubaila.png" }
            }
        };

        var erbil = new Province
        {
            Name = "أربيل",
            Regions = new List<Region>
            {
                new() { Name = "المركز", NameEn = "Center", Code = "ER-01", ImagePath = "/images/regions/erbil-center.png" },
                new() { Name = "عنكاوة", NameEn = "Ainkawa", Code = "ER-02", ImagePath = "/images/regions/ainkawa.png" }
            }
        };

        _context.AddRange(baghdad, basra, erbil);
        await _context.SaveChangesAsync();
    }

    private async Task SeedSampleOrderAsync()
    {
        if (await _context.Set<Order>().AnyAsync())
            return;

        var promo = await _context.Set<Promotion>().FirstOrDefaultAsync();
        if (promo is null)
            return;

        var order = new Order
        {
            OrderNumber = "ORD-1001",
            Status = OrderStatus.Confirmed,
            Source = Source.Local,
            Comments = "طلب تجريبي",
            Promotion = promo,
            Payment = new Payment
            {
                PaymentType = PaymentType.CreditCard,
                PaymentStatus = PaymentStatus.Paid,
                Gateway = "Stripe",
                PaymentId = "pi_seed_0001",
                ErrorMessage = string.Empty,
                GatewayResponse = "{\"status\":\"succeeded\"}"
            },
            Delivery = new Delivery
            {
                HoldId = "HOLD-0001",
                HoldCreatedAt = DateTime.UtcNow,
                DeliveryError = string.Empty
            },
            Pricing = new Pricing { TotalPrice = 42_000, SubTotal = 42_000, ShippingCost = 0, DiscountAmount = 0, InstallmentPrice = 0 },
            OrderItems = new List<OrderItem>
            {
                new()
                {
                    Quantity = 2, Status = OrderStatus.Confirmed,
                    Pricing = new Pricing { TotalPrice = 14_000, SubTotal = 14_000, ShippingCost = 0, DiscountAmount = 0, InstallmentPrice = 0 }
                },
                new()
                {
                    Quantity = 1, Status = OrderStatus.Confirmed,
                    Pricing = new Pricing { TotalPrice = 14_000, SubTotal = 14_000, ShippingCost = 0, DiscountAmount = 0, InstallmentPrice = 0 }
                }
            }
        };

        _context.Add(order);

        var user = await _context.Set<User>().FirstOrDefaultAsync();
        var region = await _context.Set<Region>().FirstOrDefaultAsync();
        if (user is not null && region is not null && !await _context.Set<ClientAddress>().AnyAsync())
        {
            _context.Add(new ClientAddress
            {
                User = user,
                Region = region,
                SeconderyPhone = "07701234567",
                AdressText = "بغداد - الكرخ - حي الجامعة",
                AddressPoint = "Near the university gate",
                ReceiveTime = new TimeOnly(14, 0),
                Lat = 33.3152m,
                Lng = 44.3661m
            });
        }

        await _context.SaveChangesAsync();
    }
}
