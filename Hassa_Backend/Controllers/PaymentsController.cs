using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Controllers;

[SwaggerGroup("app", "dashboard")]
public sealed class PaymentsController(IPaymentService service)
    : CrudControllerBase<PaymentDTO, PaymentCreateDTO, PaymentUpdateDTO, PaymentFilterDTO>(service);
