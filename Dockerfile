FROM mcr.microsoft.com/dotnet/sdk:6 AS build
WORKDIR /app

COPY . .

RUN dotnet restore

RUN dotnet publish -c Release -o out /p:PublishFocusOnly=true

FROM mcr.microsoft.com/dotnet/aspnet:6
WORKDIR /app

COPY --from=build /app/out .

ENV ASPNETCORE_URLS=http://:${PORT:-8080}

ENTRYPOINT ["dotnet", "TiendaVestidos.dll"]