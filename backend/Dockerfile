# La API en dos etapas: se compila con el SDK y a la imagen final solo pasa lo publicado, sobre el runtime de ASP.NET.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Primero solo los proyectos, para que la restauración de paquetes quede en caché mientras no cambien las dependencias.
COPY src/Agenda.Domain/Agenda.Domain.csproj src/Agenda.Domain/
COPY src/Agenda.Application/Agenda.Application.csproj src/Agenda.Application/
COPY src/Agenda.Infrastructure/Agenda.Infrastructure.csproj src/Agenda.Infrastructure/
COPY src/Agenda.Api/Agenda.Api.csproj src/Agenda.Api/
RUN dotnet restore src/Agenda.Api/Agenda.Api.csproj

COPY src/ src/
RUN dotnet publish src/Agenda.Api/Agenda.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .

# La imagen trae el usuario "app", sin permisos de root; la API escucha en el puerto 8080.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Agenda.Api.dll"]
