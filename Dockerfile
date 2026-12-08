# ETAPA 1: Compilación y publicación
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src

COPY TableManager.Api/ TableManager.Api/
COPY TableManager.Contracts/ TableManager.Contracts/
COPY TableManager.Modelo/ TableManager.Modelo/
COPY TableManager.Repositorio/ TableManager.Repositorio/
COPY TableManager.ApiClient/ TableManager.ApiClient/
COPY TableManager.MCPServer/ TableManager.MCPServer/

RUN dotnet restore TableManager.Api/TableManager.Api.csproj

# Publicar API
RUN dotnet publish TableManager.Api/TableManager.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

# Publicar MCPServer
RUN dotnet publish TableManager.MCPServer/TableManager.MCPServer.csproj \
    -c Release \
    -o /app/publish/mcpserver

# ETAPA 2: Entorno de ejecución
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime

WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_HTTP_PORTS=8080

EXPOSE 8080

ENTRYPOINT ["dotnet", "TableManager.Api.dll"]