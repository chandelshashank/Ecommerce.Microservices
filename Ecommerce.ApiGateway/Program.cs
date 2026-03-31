using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile("ocelot.json", optional: false, reloadOnChange: true);
builder.Services.AddOcelot(builder.Configuration);

// CORS for Angular frontend
builder.Services.AddCors(options =>
{
    options.AddPolicy("AngularApp", policy =>
    {
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// JWT Authentication at the Gateway level
var jwtKey = builder.Configuration["Jwt:Key"] ?? "EcommerceSecretKey_SuperSecure_256bit!!";
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "Ecommerce.Microservices";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "Ecommerce.Clients";

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtIssuer,
        ValidAudience = jwtAudience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ClockSkew = TimeSpan.FromMinutes(1)
    };
});

var app = builder.Build();

app.UseCors("AngularApp");

app.MapGet("/", () => Results.Ok(new
{
    Service = "Ecommerce API Gateway",
    Description = "Routes traffic to Product, Inventory, Order, Payment, and Auth services",
    Endpoints = new[]
    {
        "/api/products",
        "/api/inventory",
        "/api/orders",
        "/api/payments",
        "/api/auth/register",
        "/api/auth/login"
    }
}));

await app.UseOcelot();

app.Run();
