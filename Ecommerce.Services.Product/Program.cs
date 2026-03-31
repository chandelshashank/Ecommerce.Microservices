using Azure.Monitor.OpenTelemetry.AspNetCore;
using Ecommerce.Services.Product.Data;
using Ecommerce.Services.Product.Repositories;
using Ecommerce.Services.Product.Services;
using Ecommerce.Shared.Auth;
using Ecommerce.Shared.Caching;
using Ecommerce.Shared.Logging;
using Ecommerce.Shared.Messaging;
using Ecommerce.Shared.Resilience;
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
builder.Services.AddEcommerceLogging("ProductService");

// EF Core
builder.Services.AddDbContext<ProductDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("ProductDb")));

// Repository & Service
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<IProductService, ProductService>();

// Redis Cache
builder.Services.AddRedisCache(builder.Configuration);

// JWT Authentication
builder.Services.AddJwtAuthentication(builder.Configuration);

// Rate Limiting
builder.Services.AddEcommerceRateLimiting();

// RabbitMQ
builder.Services.AddRabbitMq(builder.Configuration);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Auto-migrate database
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ProductDbContext>();
    db.Database.EnsureCreated();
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
