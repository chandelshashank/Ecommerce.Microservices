using Ecommerce.Services.Product.Services;
using Ecommerce.Shared.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ecommerce.Services.Product.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ProductsController : ControllerBase
{
    private readonly IProductService _productService;
    private readonly ILogger<ProductsController> _logger;

    public ProductsController(IProductService productService, ILogger<ProductsController> logger)
    {
        _productService = productService;
        _logger = logger;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<IEnumerable<ProductDto>>>> GetAll(CancellationToken ct)
    {
        var products = await _productService.GetAllAsync(ct);
        return Ok(new ApiResponse<IEnumerable<ProductDto>>(true, "Products retrieved", products));
    }

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<ProductDto>>> GetById(Guid id, CancellationToken ct)
    {
        var product = await _productService.GetByIdAsync(id, ct);
        if (product is null)
            return NotFound(new ApiResponse<ProductDto>(false, "Product not found", null));

        return Ok(new ApiResponse<ProductDto>(true, "Product retrieved", product));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<ProductDto>>> Create([FromBody] CreateProductDto dto, CancellationToken ct)
    {
        var product = await _productService.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(GetById), new { id = product.Id },
            new ApiResponse<ProductDto>(true, "Product created", product));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<ProductDto>>> Update(Guid id, [FromBody] UpdateProductDto dto, CancellationToken ct)
    {
        var product = await _productService.UpdateAsync(id, dto, ct);
        if (product is null)
            return NotFound(new ApiResponse<ProductDto>(false, "Product not found", null));

        return Ok(new ApiResponse<ProductDto>(true, "Product updated", product));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
    {
        var result = await _productService.DeleteAsync(id, ct);
        if (!result)
            return NotFound(new ApiResponse<bool>(false, "Product not found", false));

        return Ok(new ApiResponse<bool>(true, "Product deleted", true));
    }

    [HttpGet("{id:guid}/stock/{quantity:int}")]
    public async Task<ActionResult<ApiResponse<bool>>> CheckStock(Guid id, int quantity, CancellationToken ct)
    {
        var available = await _productService.CheckStockAsync(id, quantity, ct);
        return Ok(new ApiResponse<bool>(true, available ? "Stock available" : "Insufficient stock", available));
    }
}
