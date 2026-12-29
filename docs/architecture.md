# JRPG Watchtower Architecture

## Runtime shape

JRPG Watchtower is a modular monolith with a separate background worker.

- `JrpgWatchtower.Api` exposes HTTP endpoints and dashboard APIs.
- `JrpgWatchtower.Worker` hosts Hangfire and executes background jobs independently of the dashboard.
- `JrpgWatchtower.Application` contains use cases and service contracts.
- `JrpgWatchtower.Infrastructure` contains EF Core, external integrations, and persistence.
- `JrpgWatchtower.Core` contains domain entities and enums.
- `JrpgWatchtower.Web` contains the React/Vite dashboard. The API serves the built files from `wwwroot`.

## Persistence

SQL Server is the source of truth. EF Core configurations enforce key relationships and uniqueness. Duplicate ingestion will use a normalized URL and a SHA-style content hash, with database-level uniqueness where possible.

## Processing boundaries

Discovery, classification, research, editorial evaluation, article writing, and publishing are separate application responsibilities. AI services are DTO-based and cannot directly mutate entities.

Automatic publication is never allowed from a non-verified news item.
