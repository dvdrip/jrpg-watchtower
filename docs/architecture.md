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

## Background jobs

The worker reads the news feeds, refreshes the wishlist and looks for released games as separate jobs. The API only reads what they save, apart from the watchlist, the sources and which games are hidden.
