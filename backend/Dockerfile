# syntax=docker/dockerfile:1

# Restores and publishes the API. The project files are copied first so the restore layer
# is reused while only the source code changes.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY .config/dotnet-tools.json .config/
COPY src/Domain/Domain.csproj src/Domain/
COPY src/Application/Application.csproj src/Application/
COPY src/Infra/Infra.csproj src/Infra/
COPY src/Api/Api.csproj src/Api/
RUN dotnet restore src/Api/Api.csproj && dotnet tool restore
COPY src/ src/
RUN dotnet publish src/Api/Api.csproj --configuration Release --no-restore --output /app/publish

# Builds an EF Core migrations bundle: one executable that applies the pending migrations.
# The connection string is only needed to build the model; the bundle does not connect here.
FROM build AS migrations-build
RUN ConnectionStrings__DefaultConnection="Host=localhost;Database=design_time" \
    dotnet ef migrations bundle --project src/Infra --startup-project src/Api \
    --configuration Release --output /app/efbundle

# Runs once before the API. The bundle builds the API host, so it reads the connection string
# from ConnectionStrings__DefaultConnection, like the API.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS migrations
WORKDIR /app
COPY --from=migrations-build /app/efbundle .
USER $APP_UID
ENTRYPOINT ["./efbundle"]

# The API image: runtime only, as a non-root user, listening on port 8080.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS api
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Api.dll"]
