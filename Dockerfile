# The API and the dashboard in one image. The worker is not included: its first Substack
# sign-in needs a visible browser.

FROM node:22-slim AS web
WORKDIR /web
COPY src/TavernBoard.Web/package.json src/TavernBoard.Web/package-lock.json ./
RUN npm ci
COPY src/TavernBoard.Web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /app
# Restored before the code is copied, so a code change doesn't download the packages again.
COPY dotnet-tools.json ./
COPY src/TavernBoard.Core/*.csproj src/TavernBoard.Core/
COPY src/TavernBoard.Application/*.csproj src/TavernBoard.Application/
COPY src/TavernBoard.Infrastructure/*.csproj src/TavernBoard.Infrastructure/
COPY src/TavernBoard.Api/*.csproj src/TavernBoard.Api/
RUN dotnet tool restore && dotnet restore src/TavernBoard.Api
COPY src/ src/

FROM build AS publish
# Only the worker uses Playwright.
RUN dotnet publish src/TavernBoard.Api -c Release --no-restore -p:PlaywrightPlatform=none -o /out

FROM build AS bundle
RUN dotnet ef migrations bundle --configuration Release \
    --project src/TavernBoard.Infrastructure --startup-project src/TavernBoard.Api -o /out/migrate

# Creates or updates the database, then stops.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS migrate
WORKDIR /app
COPY --from=bundle /out/migrate ./
USER $APP_UID
ENTRYPOINT ["./migrate"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS app
WORKDIR /app
COPY --from=publish /out ./
COPY --from=web /web/dist ./wwwroot
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "TavernBoard.Api.dll"]
