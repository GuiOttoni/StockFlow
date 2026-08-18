FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/StockFlow.Api/StockFlow.Api.csproj src/StockFlow.Api/
COPY src/StockFlow.Worker/StockFlow.Worker.csproj src/StockFlow.Worker/
COPY src/StockFlow.Shared/StockFlow.Shared.csproj src/StockFlow.Shared/
RUN dotnet restore src/StockFlow.Worker/StockFlow.Worker.csproj

COPY src/ src/
RUN dotnet publish src/StockFlow.Worker/StockFlow.Worker.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "StockFlow.Worker.dll"]
