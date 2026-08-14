using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Exceptions;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Interfaces;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public sealed class CartService(IUnitOfWork unitOfWork) : ICartService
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
                cart.AddOrIncrementItem(product, dto.Quantity);
                unitOfWork.Order.Create(cart);
            }
            else
            {
                var itemIsNew = cart.OrderItems.All(i => i.ProductId != product.Id);
                var item = cart.AddOrIncrementItem(product, dto.Quantity);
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

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            cart.SetItemQuantity(orderItemId, quantity);
            cart.UpdatedAt = DateTime.UtcNow;
            return Task.CompletedTask;
        }, cancellationToken);

        return cart.Adapt<OrderDTO>();
    }

    public async Task<OrderDTO> RemoveItemAsync(Guid orderItemId, CancellationToken cancellationToken = default)
    {
        var cart = await RequireCartAsync(cancellationToken);

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            cart.RemoveItem(orderItemId);
            cart.UpdatedAt = DateTime.UtcNow;
            return Task.CompletedTask;
        }, cancellationToken);

        return cart.Adapt<OrderDTO>();
    }

    public async Task<OrderDTO?> ClearAsync(CancellationToken cancellationToken = default)
    {
        var cart = await LoadCartAsync(RequireUserId(), trackChanges: true, cancellationToken);
        if (cart is null)
            return null;

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            foreach (var item in cart.OrderItems.ToList())
                cart.RemoveItem(item.Id);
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

    private static Guid RequireUserId()
        => CurrentUser.GetUserId()
            ?? throw new InvalidOperationException("Unable to resolve the current user.");
}
