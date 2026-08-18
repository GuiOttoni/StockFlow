using Microsoft.EntityFrameworkCore;
using StockFlow.Api.Auth;
using StockFlow.Api.Data;
using StockFlow.Api.Entities;

namespace StockFlow.Api.Endpoints;

public sealed record RegisterRequest(string Email, string Password);
public sealed record LoginRequest(string Email, string Password);
public sealed record AuthResponse(string Token, string Email);

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/register", async (RegisterRequest req, StockFlowDbContext db, IJwtTokenService jwt) =>
        {
            if (string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(req.Password) || req.Password.Length < 6)
            {
                return Results.BadRequest(new { error = "Email is required and password must be at least 6 characters." });
            }

            var email = req.Email.Trim().ToLowerInvariant();
            if (await db.Users.AnyAsync(u => u.Email == email))
            {
                return Results.Conflict(new { error = "A user with this email already exists." });
            }

            var user = new User
            {
                Email = email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password)
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();

            return Results.Ok(new AuthResponse(jwt.CreateToken(user), user.Email));
        });

        group.MapPost("/login", async (LoginRequest req, StockFlowDbContext db, IJwtTokenService jwt) =>
        {
            var email = req.Email.Trim().ToLowerInvariant();
            var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email);
            if (user is null || !BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
            {
                return Results.Unauthorized();
            }

            return Results.Ok(new AuthResponse(jwt.CreateToken(user), user.Email));
        });
    }
}
