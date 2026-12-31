# Dashboard API contract

Base path `/api`. JSON uses camelCase, enums are strings, dates are ISO 8601 with offset, ids are GUIDs.
Errors use RFC 9457 problem details (`application/problem+json`); validation errors are 400 with an `errors` map.
The API has no authentication and is meant to listen on localhost only.

Paged responses: `{ items: T[], page: number, pageSize: number, totalCount: number }`.
Paged endpoints take `page` (from 1, default 1) and `pageSize` (1-100, default 20); values out of range return 400.

## Overview

`GET /api/dashboard/summary`

```
{ activeWatchlistEntries, activeSources, totalNewsItems, discoveredLast24Hours,
  lastSourceCheckAt: string | null }
```

## Watchlist

`WatchlistEntryDto`: `{ id, targetType: "Game" | "Franchise", name, description, priority: "Low" | "Medium" | "High", isActive, createdAt, aliases: string[], excludedTopics: string[] }`

- `GET /api/watchlist` -> `WatchlistEntryDto[]`, active first, then priority descending, then name
- `POST /api/watchlist` body `{ targetType, name, description?, priority, aliases, excludedTopics }` -> 201 + dto. Reuses an existing game/franchise with the same name (case-insensitive); 409 if that target is already on the watchlist
- `PUT /api/watchlist/{id}` body `{ priority, isActive, aliases, excludedTopics }` -> 200 + dto, or 404
- `DELETE /api/watchlist/{id}` -> 204 or 404. Removes the entry, keeps the game/franchise

Names, aliases and topics are trimmed, non-empty, at most 200 characters; duplicates (case-insensitive) are dropped.

## News sources

`NewsSourceDto`: `{ id, name, websiteUrl, feedUrl: string | null, sourceType: "Rss" | "Website" | "SearchProvider", isActive, reliabilityLevel: "Low" | "Medium" | "High" | "Official", lastCheckedAt: string | null, createdAt }`

- `GET /api/sources` -> `NewsSourceDto[]` by name
- `POST /api/sources` body `{ name, websiteUrl, feedUrl?, sourceType, reliabilityLevel }` -> 201 + dto. URLs must be absolute http(s); `feedUrl` is required for `Rss`
- `PUT /api/sources/{id}` same body plus `isActive` -> 200 + dto, or 404

Sources are deactivated, not deleted, because news items refer to them.

## News

`NewsListItemDto`: `{ id, title, originalUrl, publishedAt: string | null, discoveredAt, sourceNames: string[] }`

- `GET /api/news?watchlistOnly=&search=&page=&pageSize=` -> paged, newest `publishedAt` first (`discoveredAt` if that is missing or later); `search` matches title, at most 500 characters (400 above that); `watchlistOnly=true` keeps stories whose title or source name contains the name or an alias of an active watchlist entry as whole words (accents, ™, ® and apostrophe or dash styles don't matter; Japanese, Chinese and Korean names match anywhere), unless the title contains one of that entry's excluded topics. It also keeps release news about wishlisted games, which has no `sources` and `["Steam release dates"]` as `sourceNames`
- `GET /api/news/{id}` -> `NewsListItemDto` plus `{ description: string | null, sources: { name, url, title: string | null, isPrimarySource, isIndependentConfirmation }[] }`, or 404

## Coming soon

`UpcomingGameDto`: `{ id, steamAppId: number, title, summary, imageUrl: string | null, releaseDate: string | null, releasePrecision: "Unknown" | "Year" | "Quarter" | "Month" | "Day", previousReleaseDate: string | null, previousReleasePrecision, releaseChangedAt: string | null, isEarlyAccess, combat: "NotStated" | "TurnBased" | "TacticalTurnBased" | "Action" | "TurnBasedAndAction", hasParty, partyQuote: string | null, partySize: string | null, hasRecruiting: boolean | null, recruitCount: string | null, isRecruitCountSpoiler, hasTownBuilding: boolean | null, townBuildingQuote: string | null, players, isHidden }`

`ReleasedGameDto`: `{ id, steamAppId: number, title, summary, imageUrl: string | null, releaseDate: string, isRecent, isWishlisted, reviewPercent: number | null, reviewCount: number | null, isEarlyAccess, combat, hasParty, partyQuote: string | null, partySize: string | null, hasRecruiting: boolean | null, recruitCount: string | null, isRecruitCountSpoiler, hasTownBuilding: boolean | null, townBuildingQuote: string | null, players, isHidden }`

- `GET /api/upcoming-games` -> `UpcomingGameDto[]`, earliest `releaseDate` first, games without a date last
- `GET /api/released-games` -> `ReleasedGameDto[]`, wishlisted games first, then the closest matches

`releaseDate` and `previousReleaseDate` are dates without a time (`yyyy-MM-dd`). When only a month, quarter or year is known, they hold the last day of that period. `players` is comma-separated text, such as `Single-player, Online co-op`, and can be empty. The list is empty until `Steam:WishlistId` is set in the worker.

## Health

- `GET /api/health` -> `{ status: "healthy", service: "TavernBoard.Api" }`. It only shows that the API is running; it doesn't check the database
