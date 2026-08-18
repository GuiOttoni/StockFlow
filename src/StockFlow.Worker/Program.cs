using Microsoft.EntityFrameworkCore;
using StockFlow.Shared.Messaging;
using StockFlow.Worker;
using StockFlow.Worker.Data;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.Configure<RabbitMqOptions>(builder.Configuration.GetSection(RabbitMqOptions.SectionName));

var connectionString = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("Missing ConnectionStrings:Postgres");
builder.Services.AddDbContextFactory<NotificationsDbContext>(opts => opts.UseNpgsql(connectionString));

builder.Services.AddHostedService<LowStockAlertConsumer>();

var host = builder.Build();
host.Run();
