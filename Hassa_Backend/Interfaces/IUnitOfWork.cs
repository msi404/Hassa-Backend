namespace Hassa_Backend.Interfaces;

public interface IUnitOfWork
{
    IProductRepository Product { get; }
    IBrandRepository Brand { get; }
    IPlatformRepository Platform { get; }
    ICardsRegionRepository CardsRegion { get; }
    IPricingRepository Pricing { get; }
    IPromotionRepository Promotion { get; }

    IOrderRepository Order { get; }
    IOrderItemRepository OrderItem { get; }
    IPaymentRepository Payment { get; }
    IDeliveryRepository Delivery { get; }

    IProvinceRepository Province { get; }
    IRegionRepository Region { get; }
    IClientAddressRepository ClientAddress { get; }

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
}
