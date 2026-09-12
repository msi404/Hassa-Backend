using Hassa_Backend.Data;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Entities.UserManagment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hassa_Backend.Repositories;

public sealed class UnitOfWork(
    AppData context,
    Lazy<IOrderRepository> orderRepository,
    Lazy<IOrderItemRepository> orderItemRepository,
    Lazy<IPaymentRepository> paymentRepository,
    Lazy<IPaymentTransactionRepository> paymentTransactionRepository,
    Lazy<IDeliveryRepository> deliveryRepository,
    Lazy<IProvinceRepository> provinceRepository,
    Lazy<IRegionRepository> regionRepository,
    Lazy<IClientAddressRepository> clientAddressRepository,
    Lazy<IUserPaymentMethodRepository> userPaymentMethodRepository,
    Lazy<IBrandRepository> brandRepository,
    Lazy<IBannerRepository> bannerRepository,
    Lazy<IPlatformRepository> platformRepository,
    Lazy<IPlatformTypeRepository> platformTypeRepository,
    Lazy<ICardsRegionRepository> cardsRegionRepository,
    Lazy<IPromotionRepository> promotionRepository,
    Lazy<IProductRepository> productRepository,
    Lazy<ICardIssuanceRepository> cardIssuanceRepository,
    Lazy<IBeinConnectSubscriptionRepository> beinConnectSubscriptionRepository,
    Lazy<IOfferRepository> offerRepository,
    Lazy<IOfferItemRepository> offerItemRepository,
    Lazy<IBeinConnectSubscriptionRepository> beinConnectSubscriptionRepository)
    : IUnitOfWork, IAsyncDisposable
{
    private IDbContextTransaction? _currentTransaction;

    public IOrderRepository Order => orderRepository.Value;
    public IOrderItemRepository OrderItem => orderItemRepository.Value;
    public IPaymentRepository Payment => paymentRepository.Value;
    public IPaymentTransactionRepository PaymentTransaction => paymentTransactionRepository.Value;
    public IDeliveryRepository Delivery => deliveryRepository.Value;

    public IProvinceRepository Province => provinceRepository.Value;
    public IRegionRepository Region => regionRepository.Value;
    public IClientAddressRepository ClientAddress => clientAddressRepository.Value;
    public IUserPaymentMethodRepository UserPaymentMethod => userPaymentMethodRepository.Value;

    public IBrandRepository Brand => brandRepository.Value;
    public IBannerRepository Banner => bannerRepository.Value;
    public IPlatformRepository Platform => platformRepository.Value;
    public IPlatformTypeRepository PlatformType => platformTypeRepository.Value;
    public ICardsRegionRepository CardsRegion => cardsRegionRepository.Value;
    public IPromotionRepository Promotion => promotionRepository.Value;
    public IProductRepository Product => productRepository.Value;
    public ICardIssuanceRepository CardIssuance => cardIssuanceRepository.Value;
    public IBeinConnectSubscriptionRepository BeinConnectSubscription => beinConnectSubscriptionRepository.Value;

    public IOfferRepository Offer => offerRepository.Value;
    public IOfferItemRepository OfferItem => offerItemRepository.Value;

    public IBeinConnectSubscriptionRepository BeinConnectSubscription => beinConnectSubscriptionRepository.Value;

    public IRepositoryBase<T> Repository<T>() where T : class
    {
        object repository = true switch
        {
            _ when typeof(T) == typeof(Order) => Order,
            _ when typeof(T) == typeof(OrderItem) => OrderItem,
            _ when typeof(T) == typeof(Payment) => Payment,
            _ when typeof(T) == typeof(PaymentTransaction) => PaymentTransaction,
            _ when typeof(T) == typeof(Delivery) => Delivery,
            _ when typeof(T) == typeof(Province) => Province,
            _ when typeof(T) == typeof(Region) => Region,
            _ when typeof(T) == typeof(ClientAddress) => ClientAddress,
            _ when typeof(T) == typeof(UserPaymentMethod) => UserPaymentMethod,
            _ when typeof(T) == typeof(Brand) => Brand,
            _ when typeof(T) == typeof(Banner) => Banner,
            _ when typeof(T) == typeof(Platform) => Platform,
            _ when typeof(T) == typeof(PlatformType) => PlatformType,
            _ when typeof(T) == typeof(CardsRegion) => CardsRegion,
            _ when typeof(T) == typeof(Promotion) => Promotion,
            _ when typeof(T) == typeof(Product) => Product,
            _ when typeof(T) == typeof(CardIssuance) => CardIssuance,
            _ when typeof(T) == typeof(BeinConnectSubscription) => BeinConnectSubscription,
            _ when typeof(T) == typeof(Offer) => Offer,
            _ when typeof(T) == typeof(OfferItem) => OfferItem,
            _ when typeof(T) == typeof(BeinConnectSubscription) => BeinConnectSubscription,
            _ => throw new InvalidOperationException($"No repository is registered for entity type '{typeof(T).Name}'.")
        };

        return (IRepositoryBase<T>)repository;
    }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return context.SaveChangesAsync(cancellationToken);
    }

    public async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_currentTransaction is not null)
            return;

        _currentTransaction = await context.Database.BeginTransactionAsync(cancellationToken);
    }

    public async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_currentTransaction is null)
            return;

        await context.SaveChangesAsync(cancellationToken);
        await _currentTransaction.CommitAsync(cancellationToken);
        await DisposeTransactionAsync();
    }

    public async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_currentTransaction is null)
            return;

        await _currentTransaction.RollbackAsync(cancellationToken);
        await DisposeTransactionAsync();
    }

    public async Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken = default)
    {
        if (_currentTransaction is not null)
        {
            await action(cancellationToken);
            return;
        }

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            await action(cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default)
    {
        if (_currentTransaction is not null)
            return await action(cancellationToken);

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var result = await action(cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return result;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public Task<TResult> ExecuteWithTransactionLockAsync<TResult>(
        Guid lockKey,
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default)
        => ExecuteWithTransactionLockAsync([lockKey], action, cancellationToken);

    public async Task<TResult> ExecuteWithTransactionLockAsync<TResult>(
        IReadOnlyCollection<Guid> lockKeys,
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default)
    {
        if (_currentTransaction is not null)
            return await action(cancellationToken);

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            // Transaction-scoped PostgreSQL advisory locks serialize access to the same logical
            // resources (an order, a promotion, ...) across requests and application instances.
            // Unrelated resources still run concurrently. Locks are acquired in a fixed order so
            // two callers needing the same set of keys can never wait on each other in reverse
            // order and deadlock, and are released automatically on commit/rollback.
            var lockIds = lockKeys
                .Select(key => BitConverter.ToInt64(key.ToByteArray(), 0))
                .Distinct()
                .OrderBy(id => id);
            foreach (var lockId in lockIds)
            {
                await context.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT pg_advisory_xact_lock({lockId})",
                    cancellationToken);
            }

            _currentTransaction = transaction;
            var result = await action(cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            _currentTransaction = null;

            return result;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            _currentTransaction = null;
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DisposeTransactionAsync();
    }

    private async Task DisposeTransactionAsync()
    {
        if (_currentTransaction is null)
            return;

        await _currentTransaction.DisposeAsync();
        _currentTransaction = null;
    }
}
