using Microsoft.EntityFrameworkCore;
using StockFlow.Api.Data;
using StockFlow.Api.Entities;

namespace StockFlow.Api.Endpoints;

public sealed record CreateProductRequest(string Sku, string Name, int Quantity, decimal Price, int LowStockThreshold);
public sealed record ProductResponse(Guid Id, string Sku, string Name, int Quantity, decimal Price, int LowStockThreshold);

public static class ProductEndpoints
{
    public static void MapProductEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/products").WithTags("Products").RequireAuthorization();

        group.MapGet("/", async (StockFlowDbContext db) =>
        {
            var products = await db.Products
                .OrderBy(p => p.Name)
                .Select(p => new ProductResponse(p.Id, p.Sku, p.Name, p.Quantity, p.Price, p.LowStockThreshold))
                .ToListAsync();
            return Results.Ok(products);
        });

        group.MapGet("/{id:guid}", async (Guid id, StockFlowDbContext db) =>
        {
            var product = await db.Products.FindAsync(id);
            return product is null
                ? Results.NotFound()
                : Results.Ok(new ProductResponse(product.Id, product.Sku, product.Name, product.Quantity, product.Price, product.LowStockThreshold));
        });

        group.MapPost("/", async (CreateProductRequest req, StockFlowDbContext db) =>
        {
            if (string.IsNullOrWhiteSpace(req.Sku) || string.IsNullOrWhiteSpace(req.Name))
            {
                return Results.BadRequest(new { error = "Sku and Name are required." });
            }

            if (await db.Products.AnyAsync(p => p.Sku == req.Sku))
            {
                return Results.Conflict(new { error = "A product with this SKU already exists." });
            }

            var product = new Product
            {
                Sku = req.Sku.Trim(),
                Name = req.Name.Trim(),
                Quantity = req.Quantity,
                Price = req.Price,
                LowStockThreshold = req.LowStockThreshold
            };
            db.Products.Add(product);
            await db.SaveChangesAsync();

            return Results.Created($"/api/products/{product.Id}",
                new ProductResponse(product.Id, product.Sku, product.Name, product.Quantity, product.Price, product.LowStockThreshold));
        });
    }
}
