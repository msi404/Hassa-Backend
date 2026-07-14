using FluentValidation;
using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Validators.Core;

public sealed class OrderCreateDTOValidator : AbstractValidator<OrderCreateDTO>
{
    public OrderCreateDTOValidator()
    {
        RuleFor(x => x.OrderNumber).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Source).IsInEnum();
        RuleFor(x => x.PaymentId).NotEmpty();
        RuleFor(x => x.PricingId).NotEmpty();
        RuleFor(x => x.DeliveryId).NotEmpty();
        RuleForEach(x => x.OrderItems).SetValidator(new OrderItemCreateDTOValidator());
    }
}

public sealed class OrderUpdateDTOValidator : AbstractValidator<OrderUpdateDTO>
{
    public OrderUpdateDTOValidator()
    {
        RuleFor(x => x.OrderNumber).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Source).IsInEnum();
        RuleFor(x => x.PaymentId).NotEmpty();
        RuleFor(x => x.PricingId).NotEmpty();
        RuleFor(x => x.DeliveryId).NotEmpty();
    }
}
