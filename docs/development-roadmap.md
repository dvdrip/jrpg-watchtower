# Development Roadmap

## Phase 1: Foundation

- Create the solution and project boundaries.
- Implement the core domain model and EF Core mappings.
- Add API and worker host configuration.
- Configure SQL Server and Hangfire.
- Add initial domain tests.

## Phase 2: RSS Discovery

- Implement RSS source configuration and feed retrieval.
- Normalize URLs and calculate content hashes.
- Deduplicate discovered stories.
- Add RSS provider abstraction and Hangfire schedule.

## Phase 3: AI Pipeline

- Implement classification, research, verification, editorial evaluation, and writing interfaces.
- Add structured response validation and verification guards.
- Add and configure live OpenAI and web-search adapters.

## Phase 4: Publishing

- Implement Substack browser automation.
- Track publication outcomes and retry safely.

## Phase 5: Dashboard

- Build the React/Vite watchlist, news, research, article, and publication views.
