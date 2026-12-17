
# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["PayLink.API/PayLink.API.csproj", "PayLink.API/"]
COPY ["PayLink.Wallet/PayLink.Wallet.csproj", "PayLink.Wallet/"]
RUN dotnet restore "PayLink.API/PayLink.API.csproj"

COPY . .
RUN dotnet publish "PayLink.API/PayLink.API.csproj" -c Release -o /app/publish

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Install curl for Docker health checks
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .

EXPOSE 8080

ENV ASPNETCORE_URLS=http://+:8080

ENTRYPOINT ["dotnet", "PayLink.API.dll"]
