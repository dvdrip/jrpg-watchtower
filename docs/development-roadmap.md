# Development Roadmap

## v0.1 - Foundation

- Create the solution and project boundaries.
- Implement the core domain model and EF Core mappings.
- Add API and worker host configuration.
- Configure SQL Server and Hangfire.
- Add initial domain tests.

## v0.2 - RSS Discovery

- Implement RSS source configuration and feed retrieval.
- Normalize URLs and calculate content hashes.
- Deduplicate discovered stories.
- Add RSS provider abstraction and Hangfire schedule.

## v0.3 - AI Pipeline

Removed in v0.6.

- Implement classification, research, verification, editorial evaluation, and writing interfaces.
- Add structured response validation and verification guards.
- Add and configure live OpenAI and web-search adapters.

## v0.4 - Publishing

Removed in v0.6.

- Implement Substack browser automation.
- Track publication outcomes and retry safely.

## v0.5 - Dashboard

- Build the React/Vite watchlist, news, research, article, and publication views. v0.6 removed the last three.

## v0.6 - RPG News

- Rename the project to Tavern Board and cover all RPGs.
- Read more news sources, including official Steam news.
- Add a "My games" filter that shows only news about watchlist games.
- Show which wishlisted games are coming and when, and suggest released ones.
- Show new release dates and releases of wishlisted games in News.
- Remove article writing and publishing.
