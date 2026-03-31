using Azure.Monitor.OpenTelemetry.AspNetCore;
using Ecommerce.Services.Order.Consumers;
using Ecommerce.Services.Order.Data;
using Ecommerce.Services.Order.Models;
using Ecommerce.Services.Order.Repositories;
using Ecommerce.Services.Order.Services;
using Ecommerce.Shared.Auth;
using Ecommerce.Shared.Caching;
using Ecommerce.Shared.Logging;
using Ecommerce.Shared.Messaging;
using Ecommerce.Shared.Resilience;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Azure Monitor / OpenTelemetry
var azureMonitorConnectionString = builder.Configuration["AzureMonitor:ConnectionString"];
if (!string.IsNullOrWhiteSpace(azureMonitorConnectionString))
{
    builder.Services.AddOpenTelemetry().UseAzureMonitor(o =>
    {
        o.ConnectionString = azureMonitorConnectionString;
    });
}

// Logging
builder.Services.AddEcommerceLogging("OrderService");

// EF Core
builder.Services.AddDbContext<OrderDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("OrderDb")));

// ASP.NET Core Identity
builder.Services.AddIdentity<AppUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 6;
    options.Password.RequireNonAlphanumeric = false;
    options.User.RequireUniqueEmail = true;
})
.AddEntityFrameworkStores<OrderDbContext>()
.AddDefaultTokenProviders();

// Repository & Service
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IOrderService, OrderService>();

// Redis Cache
builder.Services.AddRedisCache(builder.Configuration);

// JWT Authentication
builder.Services.AddJwtAuthentication(builder.Configuration);

// Rate Limiting
builder.Services.AddEcommerceRateLimiting();

// Resilient HTTP client for synchronous calls to Product Service
builder.Services.AddResilientHttpClient(
    "ProductService",
    builder.Configuration["ServiceUrls:ProductService"] ?? "http://localhost:5001");

// RabbitMQ
builder.Services.AddRabbitMq(builder.Configuration);

// RabbitMQ Consumers
builder.Services.AddHostedService<PaymentCompletedConsumer>();
builder.Services.AddHostedService<OrderFailedConsumer>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Auto-migrate database + seed roles
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
    db.Database.EnsureCreated();

    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    string[] roles = ["Admin", "Customer"];
    foreach (var role in roles)
    {
        if (!await roleManager.RoleExistsAsync(role))
            await roleManager.CreateAsync(new IdentityRole(role));
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
