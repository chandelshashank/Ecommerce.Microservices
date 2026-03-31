using Ecommerce.Services.Order.Services;
using Ecommerce.Shared.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Ecommerce.Services.Order.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class OrdersController : ControllerBase
{
    private readonly IOrderService _orderService;
    private readonly ILogger<OrdersController> _logger;

    public OrdersController(IOrderService orderService, ILogger<OrdersController> logger)
    {
        _orderService = orderService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IEnumerable<OrderDto>>>> GetAll(CancellationToken ct)
    {
        var orders = await _orderService.GetAllAsync(ct);
        return Ok(new ApiResponse<IEnumerable<OrderDto>>(true, "Orders retrieved", orders));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<OrderDto>>> GetById(Guid id, CancellationToken ct)
    {
        var order = await _orderService.GetByIdAsync(id, ct);
        if (order is null)
            return NotFound(new ApiResponse<OrderDto>(false, "Order not found", null));

        return Ok(new ApiResponse<OrderDto>(true, "Order retrieved", order));
    }

    [HttpPost]
    [EnableRateLimiting("OrderPlacement")]
    public async Task<ActionResult<ApiResponse<OrderDto>>> PlaceOrder([FromBody] CreateOrderDto dto, CancellationToken ct)
    {
        try
        {
            var order = await _orderService.PlaceOrderAsync(dto, ct);
            return CreatedAtAction(nameof(GetById), new { id = order.Id },
                new ApiResponse<OrderDto>(true, "Order placed successfully", order));
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Order placement failed");
            return BadRequest(new ApiResponse<OrderDto>(false, ex.Message, null));
        }
    }
}
