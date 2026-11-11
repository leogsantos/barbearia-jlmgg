# Etapa 1: compilar
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copia só os .csproj primeiro: o restore das dependências fica em cache
# e não refaz a cada mudança de código.
COPY src/BarberShop.Core/BarberShop.Core.csproj src/BarberShop.Core/
COPY src/BarberShop.Api/BarberShop.Api.csproj src/BarberShop.Api/
RUN dotnet restore src/BarberShop.Api/BarberShop.Api.csproj

# Agora o código e a publicação
COPY src/ src/
RUN dotnet publish src/BarberShop.Api/BarberShop.Api.csproj -c Release -o /app --no-restore

# Etapa 2: rodar
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:5174
EXPOSE 5174
ENTRYPOINT ["dotnet", "BarberShop.Api.dll"]
