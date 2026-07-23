using FluentValidation;
using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Validators.Core;

public sealed class OrderCreateDTOValidator : AbstractValidator<OrderCreateDTO>
{
    public OrderCreateDTOValidator()
    {
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.OrderNumber).MaximumLength(64);
        RuleFor(x => x.Items).NotEmpty();
        RuleForEach(x => x.Items).SetValidator(new OrderItemCreateDTOValidator());
    }
}

public sealed class OrderItemCreateDTOValidator : AbstractValidator<OrderItemCreateDTO>
{
    public OrderItemCreateDTOValidator()
    {
        RuleFor(x => x.ServiceCode).NotEmpty();
        RuleFor(x => x.Name).NotEmpty();
        RuleFor(x => x.ItemType).IsInEnum();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DiscountAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TaxAmount).GreaterThanOrEqualTo(0);
    }
}

public sealed class OrderUpdateDTOValidator : AbstractValidator<OrderUpdateDTO>
{
    public OrderUpdateDTOValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.PaymentStatus).IsInEnum();
        RuleFor(x => x.ExternalReference).MaximumLength(128);
    }
}
