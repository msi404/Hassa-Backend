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
    IBeinConnectSubscriptionRepository BeinConnectSubscription { get; }

    IOfferRepository Offer { get; }
    IOfferItemRepository OfferItem { get; }

    IBeinConnectSubscriptionRepository BeinConnectSubscription { get; }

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
        => ExecuteWithTransactionLockAsync([lockKey], action, cancellationToken);

    /// Same as the single-key overload, but holds advisory locks for every key in
    /// <paramref name="lockKeys"/> for the life of the transaction - use when a single critical
    /// section must be serialized against more than one resource (e.g. an order and the
    /// promotion applied to it).
    Task<TResult> ExecuteWithTransactionLockAsync<TResult>(
        IReadOnlyCollection<Guid> lockKeys,
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default)
        => ExecuteInTransactionAsync(action, cancellationToken);
}
