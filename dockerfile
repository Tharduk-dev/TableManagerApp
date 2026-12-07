# ETAPA 1: Compilación y publicación de la API
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src

# Copiar únicamente los proyectos necesarios para el backend
COPY TableManager.Api/ TableManager.Api/
COPY TableManager.Contracts/ TableManager.Contracts/
COPY TableManager.Modelo/ TableManager.Modelo/
COPY TableManager.Repositorio/ TableManager.Repositorio/

# Restaurar las dependencias NuGet
RUN dotnet restore TableManager.Api/TableManager.Api.csproj

# Compilar y publicar la API
RUN dotnet publish TableManager.Api/TableManager.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

# ETAPA 2: Entorno de ejecución de la API
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime

WORKDIR /app

# Copiar el resultado de la publicación
COPY --from=build /app/publish .

# Configurar el entorno de ejecución
ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_HTTP_PORTS=8080

EXPOSE 8080

# Iniciar la API
ENTRYPOINT ["dotnet", "TableManager.Api.dll"]