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
- `src/JrpgWatchtower.Web` - React dashboard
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

## Run the dashboard

Start the API, then in another terminal:

```powershell
cd src/JrpgWatchtower.Web
npm install
npm run dev
```

Open http://localhost:5173. The dashboard is optional: the worker runs without it.

Release builds include the dashboard in the API's `wwwroot` folder, so the API serves both. The API has no sign-in and only answers on localhost. Don't expose it to a network.

## Test

```powershell
dotnet test JrpgWatchtower.sln
```

The integration tests use LocalDB, or the server in `JRPG_TEST_CONNECTION`. They create and drop their own databases.

For the dashboard, run `npm run lint`, `npm test` and `npm run build` in `src/JrpgWatchtower.Web`.

## RSS discovery

The worker runs RSS discovery every 30 minutes through Hangfire. Add active RSS news sources to the `NewsSources` table with:

- `SourceType = 0` (`Rss`)
- `IsActive = true`
- a valid `FeedUrl`
- `ReliabilityLevel` set according to the source

The discovery provider normalizes feed URLs, removes tracking parameters, computes SHA-256 content hashes, logs unavailable feeds, retries transient failures, and skips URL or content duplicates.

## AI configuration

The worker and API use the OpenAI Responses API for structured outputs; research also uses its built-in web search. Set `OPENAI_API_KEY` in the environment (or `OpenAI__ApiKey` in local environment configuration) and optionally set `OpenAI__Model`. No credentials are committed. The default model is `gpt-4.1-mini`. Without an API key, the worker leaves discovered stories queued.

The AI services validate all responses. Verification is decided in application code using source reliability metadata from the configured source registry; model-reported reliability is not trusted. Article generation is blocked unless every confirmed claim has an official primary citation or two independent reputable confirmations, and editorial thresholds pass.

Configure `Editorial:MinimumRelevanceScore` and `Editorial:MinimumNewsworthinessScore` (both 0-100; defaults 70 and 65) to tune article eligibility. The worker classifies discovered stories, researches eligible matches, records verification reports, and creates drafts only after verification and editorial evaluation both pass.

## Substack publishing

The worker checks for approved or draft verified articles every 15 minutes. Configure `Substack:NewPostUrl` with the authenticated Substack post editor URL. Set `Substack:Headless=false` to allow the first browser session to complete login; the persistent profile is stored under the local application data directory by default.

Publishing is blocked for non-verified articles. A successful post records its URL and article status, while failures retain a bounded error and return the article to approved status for retry.
