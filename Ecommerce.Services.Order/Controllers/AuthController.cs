using Ecommerce.Services.Order.Models;
using Ecommerce.Shared.Auth;
using Ecommerce.Shared.DTOs;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Ecommerce.Services.Order.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly UserManager<AppUser> _userManager;
    private readonly SignInManager<AppUser> _signInManager;
    private readonly IJwtTokenService _tokenService;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        UserManager<AppUser> userManager,
        SignInManager<AppUser> signInManager,
        IJwtTokenService tokenService,
        ILogger<AuthController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _tokenService = tokenService;
        _logger = logger;
    }

    [HttpPost("register")]
    public async Task<ActionResult<ApiResponse<TokenResponseDto>>> Register([FromBody] RegisterDto dto)
    {
        var existingUser = await _userManager.FindByEmailAsync(dto.Email);
        if (existingUser is not null)
            return BadRequest(new ApiResponse<TokenResponseDto>(false, "Email already registered", null));

        var user = new AppUser
        {
            UserName = dto.Email,
            Email = dto.Email,
            FullName = dto.FullName
        };

        var result = await _userManager.CreateAsync(user, dto.Password);
        if (!result.Succeeded)
        {
            var errors = result.Errors.Select(e => e.Description);
            return BadRequest(new ApiResponse<TokenResponseDto>(false, "Registration failed", null, errors));
        }

        await _userManager.AddToRoleAsync(user, "Customer");

        var token = _tokenService.GenerateToken(user.Id, user.Email!, ["Customer"]);
        _logger.LogInformation("User registered: {Email}", dto.Email);

        return Ok(new ApiResponse<TokenResponseDto>(true, "Registration successful",
            new TokenResponseDto(token, user.Email!, DateTime.UtcNow.AddHours(1))));
    }

    [HttpPost("login")]
    public async Task<ActionResult<ApiResponse<TokenResponseDto>>> Login([FromBody] LoginDto dto)
    {
        var user = await _userManager.FindByEmailAsync(dto.Email);
        if (user is null)
            return Unauthorized(new ApiResponse<TokenResponseDto>(false, "Invalid credentials", null));

        var result = await _signInManager.CheckPasswordSignInAsync(user, dto.Password, lockoutOnFailure: false);
        if (!result.Succeeded)
            return Unauthorized(new ApiResponse<TokenResponseDto>(false, "Invalid credentials", null));

        var roles = await _userManager.GetRolesAsync(user);
        var token = _tokenService.GenerateToken(user.Id, user.Email!, roles);
        _logger.LogInformation("User logged in: {Email}", dto.Email);

        return Ok(new ApiResponse<TokenResponseDto>(true, "Login successful",
            new TokenResponseDto(token, user.Email!, DateTime.UtcNow.AddHours(1))));
    }
}
