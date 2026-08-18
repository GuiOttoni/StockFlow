using Microsoft.EntityFrameworkCore;
using StockFlow.Api.Data;

namespace StockFlow.Api.Endpoints;

public sealed record NotificationResponse(Guid Id, Guid ProductId, string Sku, string Message, DateTimeOffset CreatedAt);

public static class NotificationEndpoints
{
    public static void MapNotificationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/notifications").WithTags("Notifications").RequireAuthorization();

        group.MapGet("/", async (StockFlowDbContext db) =>
        {
            var notifications = await db.Notifications
                .OrderByDescending(n => n.CreatedAt)
                .Take(50)
                .Select(n => new NotificationResponse(n.Id, n.ProductId, n.Sku, n.Message, n.CreatedAt))
                .ToListAsync();
            return Results.Ok(notifications);
        });
    }
}
