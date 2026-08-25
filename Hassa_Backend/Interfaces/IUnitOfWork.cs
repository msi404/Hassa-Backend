namespace Hassa_Backend.Interfaces;

public interface IUnitOfWork
{
    IOrderRepository Order { get; }
    IOrderItemRepository OrderItem { get; }
    IPaymentRepository Payment { get; }
    IPaymentTransactionRepository PaymentTransaction { get; }
    IDeliveryRepository Delivery { get; }

    IProvinceRepository Province { get; }
    IRegionRepository Region { get; }
    IClientAddressRepository ClientAddress { get; }
    IUserPaymentMethodRepository UserPaymentMethod { get; }

    IBrandRepository Brand { get; }
    IBannerRepository Banner { get; }
    IPlatformRepository Platform { get; }
    IPlatformTypeRepository PlatformType { get; }
    ICardsRegionRepository CardsRegion { get; }
    IPromotionRepository Promotion { get; }
    IProductRepository Product { get; }
    ICardIssuanceRepository CardIssuance { get; }

    IOfferRepository Offer { get; }
    IOfferItemRepository OfferItem { get; }

    IRepositoryBase<T> Repository<T>() where T : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    Task BeginTransactionAsync(CancellationToken cancellationToken = default);
    Task CommitTransactionAsync(CancellationToken cancellationToken = default);
    Task RollbackTransactionAsync(CancellationToken cancellationToken = default);
    Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken = default);
    Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default);

    Task<TResult> ExecuteWithTransactionLockAsync<TResult>(
        Guid lockKey,
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default)
        => ExecuteInTransactionAsync(action, cancellationToken);
}
