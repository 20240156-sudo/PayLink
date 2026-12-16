FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["PayLink.MockBillers.csproj", "./"]
RUN dotnet restore "PayLink.MockBillers.csproj"
COPY . .
RUN dotnet publish "PayLink.MockBillers.csproj" -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "PayLink.MockBillers.dll"]
