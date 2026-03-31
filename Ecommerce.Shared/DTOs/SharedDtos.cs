namespace Ecommerce.Shared.DTOs;

public sealed record ProductDto(Guid Id, string Name, string Description, decimal Price, int StockQuantity);

public sealed record CreateProductDto(string Name, string Description, decimal Price, int StockQuantity);

public sealed record UpdateProductDto(string Name, string Description, decimal Price);

public sealed record InventoryDto(Guid Id, Guid ProductId, int Quantity, string Warehouse);

public sealed record UpdateInventoryDto(Guid ProductId, int QuantityChange, string Reason);

public sealed record OrderDto(Guid Id, Guid ProductId, int Quantity, decimal TotalAmount, string CustomerEmail, string Status, DateTime CreatedAt);

public sealed record CreateOrderDto(Guid ProductId, int Quantity, string CustomerEmail);

public sealed record PaymentDto(Guid Id, Guid OrderId, decimal Amount, string Status, DateTime ProcessedAt);

public sealed record ProcessPaymentDto(Guid OrderId, decimal Amount, string CustomerEmail);

public sealed record ApiResponse<T>(bool Success, string Message, T? Data, IEnumerable<string>? Errors = null);

// ── Auth DTOs ──
public sealed record RegisterDto(string Email, string Password, string FullName);

public sealed record LoginDto(string Email, string Password);

public sealed record TokenResponseDto(string Token, string Email, DateTime Expiry);

// ── Cart DTOs ──
public sealed record CartItemDto(Guid ProductId, string ProductName, decimal Price, int Quantity);

public sealed record CartDto(IEnumerable<CartItemDto> Items, decimal TotalAmount);
