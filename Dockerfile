# ETAPA 1: Construir la aplicación
# Usa la imagen oficial de .NET 11 SDK para compilar el proyecto
FROM mcr.microsoft.com/dotnet/sdk:11 AS build
WORKDIR /app

# Copiar todos los archivos del proyecto
COPY . .

# Restaurar paquetes NuGet (más rápido si solo cambian archivos de dependencias)
RUN dotnet restore

# Publicar la aplicación en modo Release y carpeta 'out'
# -c Release: modo de producción
# -o out: carpeta de salida
RUN dotnet publish -c Release -o out /p:PublishFocusOnly=true

# ETAPA 2: Ejecutar la aplicación
# Usa la imagen del runtime de .NET 11 (más ligera que el SDK)
FROM mcr.microsoft.com/dotnet/aspnet:11
WORKDIR /app

# Copiar los archivos publicados de la etapa anterior
COPY --from=build /app/out .

# Configurar el puerto que Render asignará mediante variable de entorno PORT
# Kestrel (el servidor web de .NET) escuchará en este puerto
ENV ASPNETCORE_URLS=http://:${PORT:-8080}

# Ejecutar la aplicación
ENTRYPOINT ["dotnet", "TiendaVestidos.dll"]