using Azure.Monitor.OpenTelemetry.AspNetCore;
using Ecommerce.Services.Payment.Consumers;
using Ecommerce.Services.Payment.Data;
using Ecommerce.Services.Payment.Repositories;
using Ecommerce.Services.Payment.Services;
using Ecommerce.Shared.Auth;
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
builder.Services.AddEcommerceLogging("PaymentService");

// EF Core
builder.Services.AddDbContext<PaymentDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("PaymentDb")));

// Repository & Service
builder.Services.AddScoped<IPaymentRepository, PaymentRepository>();
builder.Services.AddScoped<IPaymentService, PaymentService>();

// JWT Authentication
builder.Services.AddJwtAuthentication(builder.Configuration);

// Rate Limiting
builder.Services.AddEcommerceRateLimiting();

// RabbitMQ
builder.Services.AddRabbitMq(builder.Configuration);

// RabbitMQ Consumers
builder.Services.AddHostedService<InventoryReservedConsumer>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Auto-migrate database
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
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
