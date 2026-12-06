# JRPG Watchtower

JRPG Watchtower is a self-hosted .NET application that discovers, verifies, writes, and publishes JRPG news.

## Phase 1 status

The foundation is implemented:

- .NET 10 modular monolith solution
- Core game, franchise, watchlist, news, article, publication, and processing entities
- Entity Framework Core SQL Server persistence
- Initial database migration
- ASP.NET Core API host
- Separate Hangfire worker host
- Unit test project
- Architecture and development roadmap documents

## Solution layout

- `src/JrpgWatchtower.Api` - HTTP API
- `src/JrpgWatchtower.Application` - application use cases and contracts
- `src/JrpgWatchtower.Core` - domain entities and enums
- `src/JrpgWatchtower.Infrastructure` - EF Core and external integrations
- `src/JrpgWatchtower.Worker` - background jobs
- `src/JrpgWatchtower.Web` - React dashboard (planned)
- `tests/` - unit and integration tests
- `docs/` - architecture and roadmap

## Run the API

```powershell
dotnet run --project src/JrpgWatchtower.Api/JrpgWatchtower.Api.csproj
```

Configure `ConnectionStrings:JrpgWatchtower` with SQL Server or LocalDB before applying migrations:

```powershell
dotnet ef database update --project src/JrpgWatchtower.Infrastructure/JrpgWatchtower.Infrastructure.csproj --startup-project src/JrpgWatchtower.Api/JrpgWatchtower.Api.csproj
```

## Test

```powershell
dotnet test JrpgWatchtower.sln
```

## RSS discovery

The worker runs RSS discovery every 30 minutes through Hangfire. Add active RSS news sources to the `NewsSources` table with:

- `SourceType = 0` (`Rss`)
- `IsActive = true`
- a valid `FeedUrl`
- `ReliabilityLevel` set according to the source

The discovery provider normalizes feed URLs, removes tracking parameters, computes SHA-256 content hashes, logs unavailable feeds, retries transient failures, and skips URL or content duplicates.

## AI pipeline status

The application defines typed contracts and validates classification, research, and editorial responses. Verification is decided in application code using source reliability metadata from the configured source registry; model-reported reliability is not trusted. Article generation is blocked unless every confirmed claim has an official primary citation or two independent reputable confirmations, and editorial thresholds pass.

Live OpenAI and web-search adapters are not configured yet.
