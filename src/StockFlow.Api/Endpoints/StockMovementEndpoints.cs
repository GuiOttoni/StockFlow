using Microsoft.EntityFrameworkCore;
using StockFlow.Api.Data;
using StockFlow.Api.Entities;
using StockFlow.Api.Messaging;
using StockFlow.Shared.Events;

namespace StockFlow.Api.Endpoints;

public sealed record CreateMovementRequest(MovementType Type, int Quantity, string? Note);

public sealed record MovementResponse(
    Guid Id, Guid ProductId, MovementType Type, int Quantity, string? Note, DateTimeOffset CreatedAt, int ResultingQuantity);

public static class StockMovementEndpoints
{
    public static void MapStockMovementEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/products/{productId:guid}/movements")
            .WithTags("StockMovements")
            .RequireAuthorization();

        group.MapGet("/", async (Guid productId, StockFlowDbContext db) =>
        {
            var movements = await db.StockMovements
                .Where(m => m.ProductId == productId)
                .OrderByDescending(m => m.CreatedAt)
                .Select(m => new MovementResponse(m.Id, m.ProductId, m.Type, m.Quantity, m.Note, m.CreatedAt, 0))
                .ToListAsync();
            return Results.Ok(movements);
        });

        group.MapPost("/", async (
            Guid productId,
            CreateMovementRequest req,
            StockFlowDbContext db,
            IStockEventPublisher publisher,
            ILogger<Program> logger) =>
        {
            if (req.Quantity <= 0)
            {
                return Results.BadRequest(new { error = "Quantity must be greater than zero." });
            }

            var product = await db.Products.FindAsync(productId);
            if (product is null)
            {
                return Results.NotFound(new { error = "Product not found." });
            }

            var previousQuantity = product.Quantity;

            if (req.Type == MovementType.Out && req.Quantity > product.Quantity)
            {
                return Results.BadRequest(new { error = $"Cannot remove {req.Quantity} units; only {product.Quantity} in stock." });
            }

            product.Quantity += req.Type == MovementType.In ? req.Quantity : -req.Quantity;

            var movement = new StockMovement
            {
                ProductId = product.Id,
                Type = req.Type,
                Quantity = req.Quantity,
                Note = req.Note
            };
            db.StockMovements.Add(movement);
            await db.SaveChangesAsync();

            // Publish the event only after the write commits, so the event never lies about state.
            var levelChanged = new StockLevelChanged(
                product.Id, product.Sku, product.Name, previousQuantity, product.Quantity,
                req.Type.ToString(), req.Quantity, DateTimeOffset.UtcNow);

            try
            {
                await publisher.PublishStockLevelChangedAsync(levelChanged);

                if (product.Quantity <= product.LowStockThreshold)
                {
                    await publisher.PublishLowStockThresholdReachedAsync(new LowStockThresholdReached(
                        product.Id, product.Sku, product.Name, product.Quantity, product.LowStockThreshold, DateTimeOffset.UtcNow));
                }
            }
            catch (Exception ex)
            {
                // The stock movement itself already succeeded and is durable in Postgres;
                // a broker hiccup should not roll back an already-committed inventory change.
                // In production this would go to an outbox table instead of being best-effort.
                logger.LogError(ex, "Failed to publish stock event for product {ProductId}", product.Id);
            }

            return Results.Created(
                $"/api/products/{product.Id}/movements/{movement.Id}",
                new MovementResponse(movement.Id, movement.ProductId, movement.Type, movement.Quantity, movement.Note, movement.CreatedAt, product.Quantity));
        });
    }
}
