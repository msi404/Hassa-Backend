using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Exceptions;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Interfaces;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public sealed class CartService(
    IUnitOfWork unitOfWork,
    ICartReservationService reservationService) : ICartService
{
    public async Task<OrderDTO?> GetCartAsync(CancellationToken cancellationToken = default)
    {
        var cart = await LoadCartAsync(RequireUserId(), trackChanges: false, cancellationToken);
        return cart?.Adapt<OrderDTO>();
    }

    public async Task<OrderDTO> AddItemAsync(AddCartItemDTO dto, CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();

        var product = await unitOfWork.Product
            .FindByCondition(p => p.Id == dto.ProductId, trackChanges: false)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new ResourceNotFoundException($"Product '{dto.ProductId}' was not found.");

        var cart = await LoadCartAsync(userId, trackChanges: true, cancellationToken);
        var existingItem = cart?.OrderItems.FirstOrDefault(i => i.ProductId == product.Id);
        var requestedQuantity = (existingItem?.Quantity ?? 0) + dto.Quantity;
        EnsureProductCanBeReserved(product, requestedQuantity, cart);

        var reservationsNeeded = reservationService.RequiresProviderReservation(product)
            ? Math.Max(0, requestedQuantity - (existingItem?.ProviderReservationIds.Count ?? 0))
            : 1;
        var reservations = await reservationService.ReserveAsync(product, reservationsNeeded, cancellationToken);

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            if (cart is null)
            {
                cart = new Order
                {
                    Id = Guid.NewGuid(),
                    CreatedAt = DateTime.UtcNow,
                    UserId = userId,
                    Status = OrderStatus.Draft,
                    PaymentStatus = PaymentStatus.Pending,
                    Currency = product.Currency,
                    OrderNumber = Order.GenerateNumber()
                };
                var item = cart.AddOrIncrementItem(product, dto.Quantity);
                item.AddProviderReservations(reservations);
                unitOfWork.Order.Create(cart);
            }
            else
            {
                var itemIsNew = cart.OrderItems.All(i => i.ProductId != product.Id);
                var item = cart.AddOrIncrementItem(product, dto.Quantity);
                item.AddProviderReservations(reservations);
                if (itemIsNew)
                    unitOfWork.OrderItem.Create(item);
                cart.UpdatedAt = DateTime.UtcNow;
            }

            return Task.CompletedTask;
        }, cancellationToken);

        return cart!.Adapt<OrderDTO>();
    }

    public async Task<OrderDTO> UpdateItemAsync(Guid orderItemId, int quantity, CancellationToken cancellationToken = default)
    {
        var cart = await RequireCartAsync(cancellationToken);
        var item = cart.OrderItems.FirstOrDefault(i => i.Id == orderItemId)
            ?? throw new CartException("The cart item was not found.", StatusCodes.Status404NotFound);

        IReadOnlyList<string> reservations = [];
        if (quantity > item.Quantity)
        {
            EnsureProductCanBeReserved(item.Product, quantity, cart);
            var reservationsNeeded = reservationService.RequiresProviderReservation(item.Product)
                ? Math.Max(0, quantity - item.ProviderReservationIds.Count)
                : 1;
            reservations = await reservationService.ReserveAsync(item.Product, reservationsNeeded, cancellationToken);
        }

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            cart.SetItemQuantity(orderItemId, quantity);
            item.TrimProviderReservations(quantity);
            item.AddProviderReservations(reservations);
            if (cart.OrderItems.Count == 0)
                cart.ClearDeliveryInformation();
            cart.UpdatedAt = DateTime.UtcNow;
            return Task.CompletedTask;
        }, cancellationToken);

        return cart.Adapt<OrderDTO>();
    }

    public async Task<OrderDTO> RemoveItemAsync(Guid orderItemId, CancellationToken cancellationToken = default)
    {
        var cart = await RequireCartAsync(cancellationToken);

        if (cart.OrderItems.All(i => i.Id != orderItemId))
            throw new CartException("The cart item was not found.", StatusCodes.Status404NotFound);

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            cart.RemoveItem(orderItemId);
            if (cart.OrderItems.Count == 0)
                cart.ClearDeliveryInformation();
            cart.UpdatedAt = DateTime.UtcNow;
            return Task.CompletedTask;
        }, cancellationToken);

        return cart.Adapt<OrderDTO>();
    }

    public async Task<OrderDTO?> ClearAsync(CancellationToken cancellationToken = default)
    {
        var cart = await LoadCartAsync(RequireUserId(), trackChanges: true, cancellationToken);
        if (cart is null || cart.OrderItems.Count == 0)
            return null;

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            foreach (var item in cart.OrderItems.ToList())
                cart.RemoveItem(item.Id);
            cart.ClearDeliveryInformation();
            cart.UpdatedAt = DateTime.UtcNow;
            return Task.CompletedTask;
        }, cancellationToken);

        return cart.Adapt<OrderDTO>();
    }

    private async Task<Order?> LoadCartAsync(Guid userId, bool trackChanges, CancellationToken cancellationToken)
        => await unitOfWork.Order
            .FindByCondition(o => o.UserId == userId && o.Status == OrderStatus.Draft, trackChanges)
            .Include(o => o.OrderItems)
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<Order> RequireCartAsync(CancellationToken cancellationToken)
        => await LoadCartAsync(RequireUserId(), trackChanges: true, cancellationToken)
            ?? throw new InvalidOperationException("The cart is empty.");

    private static void EnsureProductCanBeReserved(Product product, int quantity, Order? cart)
    {
        if (!product.IsPublished || product.OutOfStock)
            throw new CartException(
                $"Product '{product.Id}' is currently out of stock.",
                StatusCodes.Status409Conflict);

        if (product.CartLimit > 0 && quantity > product.CartLimit)
            throw new CartException(
                $"The maximum quantity allowed for product '{product.Id}' is {product.CartLimit:0.##}.",
                StatusCodes.Status400BadRequest);

        if (cart is not null
            && cart.OrderItems.Count > 0
            && !string.Equals(cart.Currency, product.Currency, StringComparison.OrdinalIgnoreCase))
            throw new CartException("All cart items must use the same currency.");
    }

    private static Guid RequireUserId()
        => CurrentUser.GetUserId()
            ?? throw new InvalidOperationException("Unable to resolve the current user.");
}
