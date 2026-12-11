# ETAPA 1: Construir la aplicación
# Usa la imagen oficial de .NET 8 SDK para compilar el proyecto
# .NET 8 es la versión LTS con mejor compatibilidad en Render
FROM mcr.microsoft.com/dotnet/sdk:8 AS build
WORKDIR /app

# Copiar todos los archivos del proyecto
COPY . .

# Restaurar paquetes NuGet
RUN dotnet restore

# Publicar la aplicación en modo Release y carpeta 'out'
RUN dotnet publish -c Release -o out /p:PublishFocusOnly=true

# ETAPA 2: Ejecutar la aplicación
# Usa la imagen del runtime de .NET 8 (más ligera que el SDK)
FROM mcr.microsoft.com/dotnet/aspnet:8
WORKDIR /app

# Copiar los archivos publicados de la etapa anterior
COPY --from=build /app/out .

# Configurar el puerto que Render asignará mediante variable de entorno PORT
ENV ASPNETCORE_URLS=http://:${PORT:-8080}

# Ejecutar la aplicación
ENTRYPOINT ["dotnet", "TiendaVestidos.dll"]