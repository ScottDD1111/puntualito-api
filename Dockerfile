FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copiar archivos de solución y restaurar dependencias
COPY *.sln .
COPY Directory.Build.props .
COPY Directory.Packages.props .
COPY global.json .

# Copiar archivos de proyecto
COPY src/ ./src/
COPY tests/ ./tests/

# Restaurar dependencias
RUN dotnet restore

# Build
RUN dotnet build -c Release --no-restore

# Publish 
FROM build AS publish
RUN dotnet publish src/CleanArchitecture.WebApi/CleanArchitecture.WebApi.csproj -c Release -o /app/publish --no-restore

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

# Ejecutar migraciones y iniciar app
ENTRYPOINT ["dotnet", "CleanArchitecture.WebApi.dll"]