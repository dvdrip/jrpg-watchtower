# Tavern Board Architecture

## Runtime shape

Tavern Board is a modular monolith with a separate background worker.

- `TavernBoard.Api` exposes HTTP endpoints and dashboard APIs.
- `TavernBoard.Worker` hosts Hangfire and executes background jobs independently of the dashboard.
- `TavernBoard.Application` contains use cases and service contracts.
- `TavernBoard.Infrastructure` contains EF Core, external integrations, and persistence.
- `TavernBoard.Core` contains domain entities and enums.
- `TavernBoard.Web` contains the React/Vite dashboard. The API serves the built files from `wwwroot`.

## Persistence

SQL Server is the source of truth. EF Core configurations enforce key relationships and uniqueness. Duplicate ingestion will use a normalized URL and a SHA-style content hash, with database-level uniqueness where possible.

## Processing boundaries

Discovery, classification, research, editorial evaluation, article writing, and publishing are separate application responsibilities. AI services are DTO-based and cannot directly mutate entities.

Automatic publication is never allowed from a non-verified news item.
