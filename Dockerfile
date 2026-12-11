# Stage 1: Build & Publish
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Copy csproj and restore dependencies first for better layer caching
COPY ["TiendaVestidos/TiendaVestidos.csproj", "TiendaVestidos/"]
RUN dotnet restore "TiendaVestidos/TiendaVestidos.csproj"

# Copy the rest of the project and publish
COPY ["TiendaVestidos/", "TiendaVestidos/"]
WORKDIR "/src/TiendaVestidos"
RUN dotnet publish "TiendaVestidos.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Stage 2: Runtime
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_HTTP_PORTS=8080

EXPOSE 8080

ENTRYPOINT ["dotnet", "TiendaVestidos.dll"]
