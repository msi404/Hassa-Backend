using Hassa_Backend.Models.DTOs.Accounting;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services.Accounting;

public sealed partial class AccountingService
{
    private IQueryable<DashboardCustomerDTO> Customers()
        => db.Users.AsNoTracking().Select(x => new DashboardCustomerDTO
        {
            Id = x.Id, FullName = x.FullName, UserName = x.UserName,
            Email = x.Email, PhoneNumber = x.PhoneNumber, ImageUrl = x.ImageUrl
        });

    public async Task<DashboardOrderDetailsDTO?> GetOrderDetailsAsync(Guid orderId, CancellationToken ct = default)
    {
        // Project explicit safe fields rather than serializing entities or automatically mapping
        // Identity/provider objects. Query children separately to avoid Cartesian multiplication
        // and to keep the order readable when an optional relationship is absent.
        var detail = await db.Orders.IgnoreQueryFilters().AsNoTracking().Where(x => x.Id == orderId)
            .Select(x => new DashboardOrderDetailsDTO
            {
                Id = x.Id, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt,
                IsDeleted = x.IsDeleted, DeletedAt = x.DeletedAt,
                OrderNumber = x.OrderNumber, UserId = x.UserId, Status = x.Status,
                PaymentStatus = x.PaymentStatus, Currency = x.Currency, Subtotal = x.Subtotal,
                DiscountAmount = x.DiscountAmount, PromotionDiscountAmount = x.PromotionDiscountAmount,
                OfferDiscountAmount = x.OfferDiscountAmount, TaxAmount = x.TaxAmount,
                DeliveryFee = x.DeliveryFee, TotalAmount = x.TotalAmount,
                ExternalReference = x.ExternalReference, Comments = x.Comments,
                RecipientName = x.RecipientName, PhoneNumber = x.PhoneNumber,
                AdditionalPhoneNumber = x.AdditionalPhoneNumber, PreferredDeliveryTime = x.PreferredDeliveryTime,
                Note = x.Note, DeliveryAddressId = x.DeliveryAddressId, DeliveryId = x.DeliveryId,
                PaymentId = x.PaymentId, PromotionId = x.PromotionId, OfferId = x.OfferId
            }).SingleOrDefaultAsync(ct);
        if (detail is null) return null;

        detail.Customer = await Customers().SingleOrDefaultAsync(x => x.Id == detail.UserId, ct);
        if (detail.DeliveryAddressId.HasValue)
            detail.DeliveryAddress = await db.ClientAddresses.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.Id == detail.DeliveryAddressId).Select(x => new DashboardOrderAddressDTO
                {
                    Id = x.Id, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt,
                    IsDeleted = x.IsDeleted, DeletedAt = x.DeletedAt, UserId = x.UserId,
                    SecondaryPhone = x.SeconderyPhone, AddressText = x.AdressText, AddressPoint = x.AddressPoint,
                    ReceiveTime = x.ReceiveTime, Lat = x.Lat, Lng = x.Lng, Notes = x.Notes, RegionId = x.RegionId,
                    Region = x.Region == null ? null : new DashboardLocationDTO
                    {
                        Id = x.Region.Id, Name = x.Region.Name, Code = x.Region.Code,
                        CreatedAt = x.Region.CreatedAt, UpdatedAt = x.Region.UpdatedAt,
                        IsDeleted = x.Region.IsDeleted, DeletedAt = x.Region.DeletedAt
                    },
                    Province = x.Region == null || x.Region.Province == null ? null : new DashboardLocationDTO
                    {
                        Id = x.Region.Province.Id, Name = x.Region.Province.Name, Code = x.Region.Province.Code,
                        CreatedAt = x.Region.Province.CreatedAt, UpdatedAt = x.Region.Province.UpdatedAt,
                        IsDeleted = x.Region.Province.IsDeleted, DeletedAt = x.Region.Province.DeletedAt
                    }
                }).SingleOrDefaultAsync(ct);
        if (detail.DeliveryId.HasValue)
            detail.Delivery = await db.Deliveries.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.Id == detail.DeliveryId).Select(x => new DashboardOrderDeliveryDTO
                {
                    Id = x.Id, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt,
                    IsDeleted = x.IsDeleted, DeletedAt = x.DeletedAt, Status = x.Status,
                    Provider = x.Provider, ExternalReference = x.ExternalReference, Notes = x.Notes,
                    DispatchedAt = x.DispatchedAt, DeliveredAt = x.DeliveredAt
                }).SingleOrDefaultAsync(ct);

        detail.OrderItems = await db.OrderItems.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrderId == orderId).OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)
            .Select(x => new DashboardOrderItemDTO
            {
                Id = x.Id, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt,
                IsDeleted = x.IsDeleted, DeletedAt = x.DeletedAt,
                ProductId = x.ProductId, Name = x.Name, Currency = x.Currency, Quantity = x.Quantity,
                UnitPrice = x.UnitPrice, UnitDiscount = x.UnitDiscount, UnitTax = x.UnitTax,
                Subtotal = x.Subtotal, DiscountAmount = x.DiscountAmount,
                OfferDiscountAmount = x.OfferDiscountAmount, TaxAmount = x.TaxAmount, TotalPrice = x.TotalPrice,
                BeinConnectSubscription = x.BeinConnectSubscription == null ? null : new DashboardOrderSubscriptionDTO
                {
                    Id = x.BeinConnectSubscription.Id, CreatedAt = x.BeinConnectSubscription.CreatedAt,
                    UpdatedAt = x.BeinConnectSubscription.UpdatedAt, IsDeleted = x.BeinConnectSubscription.IsDeleted,
                    DeletedAt = x.BeinConnectSubscription.DeletedAt, UserId = x.BeinConnectSubscription.UserId,
                    ProvinceId = x.BeinConnectSubscription.ProvinceId, IsClaimed = x.BeinConnectSubscription.IsClaimed,
                    PhoneNumber = x.BeinConnectSubscription.PhoneNumber, FirstName = x.BeinConnectSubscription.FirstName,
                    LastName = x.BeinConnectSubscription.LastName
                }
            }).ToListAsync(ct);
        var productIds = detail.OrderItems.Select(x => x.ProductId).Distinct().ToArray();
        var products = await db.Products.IgnoreQueryFilters().AsNoTracking().Where(x => productIds.Contains(x.Id))
            .Select(x => new DashboardOrderProductDTO
            {
                Id = x.Id, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt,
                IsDeleted = x.IsDeleted, DeletedAt = x.DeletedAt, Title = x.Title, TitleEn = x.TitleEn,
                ImagePath = x.ImagePath, ApiProductId = x.ApiProductId, Source = x.Source, ProductType = x.ProductType,
                IsPublished = x.IsPublished, OutOfStock = x.OutOfStock, Currency = x.Currency, CurrentPrice = x.Price,
                BrandId = x.BrandId, PlatformId = x.PlatformId,
                Brand = x.Brand == null ? null : new DashboardCatalogReferenceDTO
                {
                    Id = x.Brand.Id, Name = x.Brand.Title, NameEn = x.Brand.TitleEn, ImagePath = x.Brand.ImagePath,
                    CreatedAt = x.Brand.CreatedAt, UpdatedAt = x.Brand.UpdatedAt,
                    IsDeleted = x.Brand.IsDeleted, DeletedAt = x.Brand.DeletedAt
                },
                Platform = x.Platform == null ? null : new DashboardCatalogReferenceDTO
                {
                    Id = x.Platform.Id, Name = x.Platform.Name, NameEn = x.Platform.NameEn, ImagePath = x.Platform.ImagePath,
                    CreatedAt = x.Platform.CreatedAt, UpdatedAt = x.Platform.UpdatedAt,
                    IsDeleted = x.Platform.IsDeleted, DeletedAt = x.Platform.DeletedAt
                },
                ParentPlatform = x.Platform == null || x.Platform.PlatformParant == null ? null : new DashboardCatalogReferenceDTO
                {
                    Id = x.Platform.PlatformParant.Id, Name = x.Platform.PlatformParant.Name,
                    NameEn = x.Platform.PlatformParant.NameEn, ImagePath = x.Platform.PlatformParant.ImagePath,
                    CreatedAt = x.Platform.PlatformParant.CreatedAt, UpdatedAt = x.Platform.PlatformParant.UpdatedAt,
                    IsDeleted = x.Platform.PlatformParant.IsDeleted, DeletedAt = x.Platform.PlatformParant.DeletedAt
                }
            }).ToDictionaryAsync(x => x.Id!.Value, ct);
        // Resolve platform types through the full ancestor chain, with batched reads and cycle protection.
        var platformIds = products.Values.Select(x => x.PlatformId).Distinct().ToArray();
        var platforms = new Dictionary<Guid, (Guid? ParentId, Guid? TypeId)>();
        while (platformIds.Length > 0)
        {
            var rows = await db.Platforms.IgnoreQueryFilters().AsNoTracking().Where(x => platformIds.Contains(x.Id))
                .Select(x => new { x.Id, x.PlatformParantId, x.PlatformTypeId }).ToListAsync(ct);
            foreach (var row in rows) platforms[row.Id] = (row.PlatformParantId, row.PlatformTypeId);
            platformIds = rows.Where(x => x.PlatformParantId.HasValue && !platforms.ContainsKey(x.PlatformParantId.Value))
                .Select(x => x.PlatformParantId!.Value).Distinct().ToArray();
        }
        var typeIds = platforms.Values.Where(x => x.TypeId.HasValue).Select(x => x.TypeId!.Value).Distinct().ToArray();
        var types = await db.PlatformTypes.IgnoreQueryFilters().AsNoTracking().Where(x => typeIds.Contains(x.Id))
            .Select(x => new DashboardCatalogReferenceDTO
            {
                Id = x.Id, Name = x.Name, NameEn = x.NameEn, ImagePath = x.ImagePath,
                CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt, IsDeleted = x.IsDeleted, DeletedAt = x.DeletedAt
            }).ToDictionaryAsync(x => x.Id!.Value, ct);
        foreach (var product in products.Values)
        {
            var visited = new HashSet<Guid>();
            Guid? platformId = product.PlatformId;
            while (platformId.HasValue && visited.Add(platformId.Value) && platforms.TryGetValue(platformId.Value, out var platform))
            {
                if (platform.TypeId.HasValue)
                {
                    product.PlatformType = types.GetValueOrDefault(platform.TypeId.Value);
                    break;
                }
                platformId = platform.ParentId;
            }
        }
        var itemIds = detail.OrderItems.Select(x => x.Id!.Value).ToArray();
        var cards = await db.Set<CardIssuance>().IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrderId == orderId && itemIds.Contains(x.OrderItemId))
            .OrderBy(x => x.UnitIndex).ThenBy(x => x.Id).Select(x => new DashboardOrderCardDTO
            {
                Id = x.Id, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt,
                IsDeleted = x.IsDeleted, DeletedAt = x.DeletedAt, OrderItemId = x.OrderItemId,
                ProductId = x.ProductId, ApiProductId = x.ApiProductId, Source = x.Source,
                UnitIndex = x.UnitIndex, Status = x.Status, ValidTo = x.ValidTo,
                HasSerialCode = !detail.IsDeleted && !x.IsDeleted && !x.OrderItem.IsDeleted
                    && x.OrderItem.OrderId == orderId && x.UnitIndex >= 0 && x.UnitIndex < x.OrderItem.Quantity
                    && x.Status == CardIssuanceStatus.Issued
                    && (!string.IsNullOrWhiteSpace(x.EncryptedSerial) || !string.IsNullOrWhiteSpace(x.SerialCode)),
                BulkOrderId = x.BulkOrderId, ReferenceId = x.ReferenceId
            }).ToListAsync(ct);
        var cardsByItem = cards.ToLookup(x => x.OrderItemId);
        foreach (var item in detail.OrderItems)
        {
            item.Product = products.GetValueOrDefault(item.ProductId);
            item.Cards = cardsByItem[item.Id!.Value].ToList();
        }

        detail.Payments = await db.Payments.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrderId == orderId).OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id)
            .Select(x => new DashboardOrderPaymentDTO
            {
                Id = x.Id, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt,
                IsDeleted = x.IsDeleted, DeletedAt = x.DeletedAt, OrderId = x.OrderId,
                PaymentType = x.PaymentType, PaymentStatus = x.PaymentStatus, Provider = x.Provider,
                Amount = x.Amount, Currency = x.Currency, ProviderReference = x.ProviderReference,
                Gateway = x.Gateway, ProviderPaymentId = x.PaymentId, ErrorMessage = x.ErrorMessage
            }).ToListAsync(ct);
        detail.Payment = detail.Payments.FirstOrDefault(x => x.Id == detail.PaymentId);
        detail.PaymentTransactions = await db.PaymentTransactions.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrderId == orderId).OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id)
            .Select(x => new DashboardOrderTransactionDTO
            {
                Id = x.Id, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt,
                IsDeleted = x.IsDeleted, DeletedAt = x.DeletedAt, Provider = x.Provider,
                TransactionId = x.TransactionId, ProviderReference = x.ProviderReference, Status = x.Status,
                Amount = x.Amount, Currency = x.Currency, FailureReason = x.FailureReason
            }).ToListAsync(ct);
        detail.PaidAtUtc = detail.PaymentTransactions.Where(x => x.Status == PaymentTransactionStatus.Succeeded)
            .Select(x => x.CreatedAt).Min();
        if (detail.PromotionId.HasValue)
            detail.Promotion = await db.Promotions.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.Id == detail.PromotionId).Select(x => new DashboardOrderPromotionDTO
                {
                    Id = x.Id, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt,
                    IsDeleted = x.IsDeleted, DeletedAt = x.DeletedAt, PromoCode = x.PromoCode,
                    DiscountType = x.DiscountType, DiscountAmount = x.DiscountAmount,
                    StartAt = x.StartAt, EndAt = x.EndAt, Active = x.Active
                }).SingleOrDefaultAsync(ct);
        if (detail.OfferId.HasValue)
            detail.Offer = await db.Offers.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.Id == detail.OfferId).Select(x => new DashboardOrderOfferDTO
                {
                    Id = x.Id, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt,
                    IsDeleted = x.IsDeleted, DeletedAt = x.DeletedAt, Title = x.Title,
                    Description = x.Description, ImagePath = x.ImagePath, DiscountPrice = x.DiscountPrice,
                    IsActive = x.IsActive, StartDate = x.StartDate, EndDate = x.EndDate,
                    ProductIds = x.Items.Where(i => !i.IsDeleted).OrderBy(i => i.DisplayOrder).ThenBy(i => i.Id)
                        .Select(i => i.ProductId).ToList()
                }).SingleOrDefaultAsync(ct);
        detail.GeneratedAtUtc = clock.GetUtcNow().UtcDateTime;
        return detail;
    }
}
