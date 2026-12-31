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

SQL Server is the source of truth. EF Core configurations enforce key relationships and uniqueness. The worker skips stories it already has, by normalized URL or by a SHA-256 hash of the content, and the database allows each normalized URL only once.

## Background jobs

The worker reads the news feeds, refreshes the wishlist and looks for released games as separate jobs. The API only reads what they save, apart from the watchlist, the sources and which games are hidden.
