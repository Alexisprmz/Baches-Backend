FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY src/Baches.Api/Baches.Api.csproj src/Baches.Api/
RUN dotnet restore src/Baches.Api/Baches.Api.csproj

COPY src/Baches.Api/ src/Baches.Api/
RUN dotnet publish src/Baches.Api/Baches.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-8080} dotnet Baches.Api.dll"]
