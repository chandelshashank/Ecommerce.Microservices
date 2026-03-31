using Ecommerce.Services.Payment.Services;
using Ecommerce.Shared.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ecommerce.Services.Payment.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PaymentsController : ControllerBase
{
    private readonly IPaymentService _paymentService;
    private readonly ILogger<PaymentsController> _logger;

    public PaymentsController(IPaymentService paymentService, ILogger<PaymentsController> logger)
    {
        _paymentService = paymentService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IEnumerable<PaymentDto>>>> GetAll(CancellationToken ct)
    {
        var payments = await _paymentService.GetAllAsync(ct);
        return Ok(new ApiResponse<IEnumerable<PaymentDto>>(true, "Payments retrieved", payments));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<PaymentDto>>> GetById(Guid id, CancellationToken ct)
    {
        var payment = await _paymentService.GetByIdAsync(id, ct);
        if (payment is null)
            return NotFound(new ApiResponse<PaymentDto>(false, "Payment not found", null));

        return Ok(new ApiResponse<PaymentDto>(true, "Payment retrieved", payment));
    }

    [HttpGet("order/{orderId:guid}")]
    public async Task<ActionResult<ApiResponse<PaymentDto>>> GetByOrderId(Guid orderId, CancellationToken ct)
    {
        var payment = await _paymentService.GetByOrderIdAsync(orderId, ct);
        if (payment is null)
            return NotFound(new ApiResponse<PaymentDto>(false, "Payment not found for this order", null));

        return Ok(new ApiResponse<PaymentDto>(true, "Payment retrieved", payment));
    }
}
