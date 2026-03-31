using Ecommerce.Services.Inventory.Services;
using Ecommerce.Shared.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ecommerce.Services.Inventory.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class InventoryController : ControllerBase
{
    private readonly IInventoryService _inventoryService;
    private readonly ILogger<InventoryController> _logger;

    public InventoryController(IInventoryService inventoryService, ILogger<InventoryController> logger)
    {
        _inventoryService = inventoryService;
        _logger = logger;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<IEnumerable<InventoryDto>>>> GetAll(CancellationToken ct)
    {
        var items = await _inventoryService.GetAllAsync(ct);
        return Ok(new ApiResponse<IEnumerable<InventoryDto>>(true, "Inventory retrieved", items));
    }

    [HttpGet("product/{productId:guid}")]
    public async Task<ActionResult<ApiResponse<InventoryDto>>> GetByProductId(Guid productId, CancellationToken ct)
    {
        var item = await _inventoryService.GetByProductIdAsync(productId, ct);
        if (item is null)
            return NotFound(new ApiResponse<InventoryDto>(false, "Inventory not found", null));

        return Ok(new ApiResponse<InventoryDto>(true, "Inventory retrieved", item));
    }

    [HttpPost("restock")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<bool>>> Restock([FromBody] UpdateInventoryDto dto, CancellationToken ct)
    {
        await _inventoryService.RestockAsync(dto.ProductId, dto.QuantityChange, dto.Reason, ct);
        return Ok(new ApiResponse<bool>(true, "Restocked successfully", true));
    }
}
