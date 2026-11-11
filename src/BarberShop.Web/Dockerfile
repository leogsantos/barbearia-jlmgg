# Etapa 1: compilar
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/BarberShop.Core/BarberShop.Core.csproj src/BarberShop.Core/
COPY src/BarberShop.Web/BarberShop.Web.csproj src/BarberShop.Web/
RUN dotnet restore src/BarberShop.Web/BarberShop.Web.csproj

COPY src/ src/
RUN dotnet publish src/BarberShop.Web/BarberShop.Web.csproj -c Release -o /app --no-restore

# Etapa 2: rodar
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:5173
EXPOSE 5173
ENTRYPOINT ["dotnet", "BarberShop.Web.dll"]
