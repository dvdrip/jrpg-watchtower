# Tavern Board

Tavern Board is a self-hosted .NET and React app for following RPGs: JRPGs, CRPGs, indie RPGs and whatever else you like. It shows which games on your Steam wishlist are coming and when, suggests released ones you may have missed, and collects RPG news. It can also write articles from that news and publish them to Substack.

## Status

The game pages, news feeds, AI verification and writing, Substack publishing, the dashboard and the Docker setup are built. Automated tests cover the code, and CI starts the Docker setup on every pull request. There is no release yet.

### Not tested yet

- Real OpenAI and Gemini requests
- Publishing to a live Substack account
- The release workflow on GitHub
- Docker starting the app again after a PC restart

**Nobody approves an article before it goes out.** Once `Substack:NewPostUrl` is set and the worker is signed in, verified articles are published automatically, including drafts. A post may also be emailed to your subscribers. Leave that setting empty until you are ready. Articles already waiting are published too, so check them before you set it.

Report security problems through [GitHub's private form](https://github.com/dvdrip/tavern-board/security/advisories/new), not in a public issue.

## Solution layout

- `src/TavernBoard.Api` - HTTP API
- `src/TavernBoard.Application` - application use cases and contracts
- `src/TavernBoard.Core` - domain entities and enums
- `src/TavernBoard.Infrastructure` - EF Core and external integrations
- `src/TavernBoard.Worker` - background jobs
- `src/TavernBoard.Web` - React dashboard
- `tests/` - unit and integration tests
- `docker/` - SQL script for the app's database login
- `docs/` - architecture, API contract, roadmap and the review bots' pictures

## Set up

First clone this repository or download it as a ZIP. To only use the app, [Docker](#run-in-docker) is the shortest way. To work on the code, follow this section.

You need the .NET 10 SDK, SQL Server or LocalDB, and Node 22.22.2 or later for the dashboard.

Set `ConnectionStrings:TavernBoard` if you don't use the default LocalDB. Then create the database before the first run, and again after pulling new migrations:

```powershell
dotnet tool restore
dotnet restore
dotnet ef database update --project src/TavernBoard.Infrastructure/TavernBoard.Infrastructure.csproj --startup-project src/TavernBoard.Api/TavernBoard.Api.csproj
```

### Moving from JRPG Watchtower

The app had this name before v0.6. To keep your data, let running jobs finish, stop the API and worker, then rename the database before you run the new version. Run this in any SQL tool, connected to `master`:

```sql
ALTER DATABASE JrpgWatchtower SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
ALTER DATABASE JrpgWatchtower MODIFY NAME = TavernBoard;
ALTER DATABASE TavernBoard SET MULTI_USER;
```

Then, if they apply to you:

- Rename the `ConnectionStrings:JrpgWatchtower` setting to `ConnectionStrings:TavernBoard`.
- To stay signed in to Substack, rename the `%LOCALAPPDATA%\JrpgWatchtower` folder to `TavernBoard`.
- If you keep worker settings in user secrets, add them again with `dotnet user-secrets`.

## Run the API and worker

```powershell
dotnet run --project src/TavernBoard.Api
```

```powershell
dotnet run --project src/TavernBoard.Worker
```

## Run the dashboard

Start the API, then in another terminal:

```powershell
cd src/TavernBoard.Web
npm install
npm run dev
```

Open http://localhost:5173. The dashboard is optional: the worker runs without it.

Release builds include the dashboard in the API's `wwwroot` folder, so the API serves both. The API has no sign-in and only answers on localhost. Don't expose it to a network.

## Run in Docker

You need Docker with Compose, such as Docker Desktop. This is optional: everything above works without it.

Copy `.env.example` to `.env` and set both passwords. The file says which characters they can have. Then use Docker for the database only, or for everything.

**Database only**, while you work on the code:

```powershell
docker compose up -d sql
```

Creating the database needs the administrator, `sa`. Open a terminal for it and use your own password:

```powershell
$env:ConnectionStrings__TavernBoard = "Server=localhost,1433;Database=TavernBoard;User Id=sa;Password=<SA_PASSWORD>;TrustServerCertificate=True"
```

In that terminal, run the three commands from [Set up](#set-up). Run them again after an update that adds migrations.

Then create the `tavern_app` login, which can only use this database. Run this again if you change `APP_PASSWORD`:

```powershell
docker compose run --rm --no-deps login
```

Start the API and the worker in other terminals, with that login:

```powershell
$env:ConnectionStrings__TavernBoard = "Server=localhost,1433;Database=TavernBoard;User Id=tavern_app;Password=<APP_PASSWORD>;TrustServerCertificate=True"
```

**Everything**:

```powershell
docker compose up -d --build
```

Open http://localhost:8080. This also creates the database and the `tavern_app` login, and applies new migrations.

The worker runs too and checks for news and games. For the game pages, set `STEAM_WISHLIST_ID` in `.env`. It is the only worker setting Docker passes on, so this worker can't use a Steam key, write articles or publish to Substack. For those, stop it with `docker compose stop worker` and run the worker on Windows with the `tavern_app` connection string above. That worker doesn't read `.env`, so set `Steam__WishlistId` for it too, or the game pages stop updating. Stop the Docker worker again after each `docker compose up`, because the two workers would share the same jobs.

The app starts again whenever Docker does. To stop it until you start it yourself, run `docker compose stop`.

The database starts empty and doesn't include your LocalDB data. It is kept in a Docker volume: `docker compose down` keeps it, and `docker compose down -v` deletes it. The ports only answer on this PC. If something already uses 1433 or 8080, change the first port number in `compose.yaml`.

## Run a release

Each release has three zips for 64-bit Windows: `api`, `worker` and `database`. They need the ASP.NET Core 10 runtime.

1. Unzip each into its own folder. If you don't use the default LocalDB, set `ConnectionStrings:TavernBoard` in the `appsettings.json` of all three.
2. Run `migrate.exe` in the database folder. Do this again after each update.
3. To publish to Substack, install the browser once from the worker folder:

   ```powershell
   powershell -ExecutionPolicy Bypass -File playwright.ps1 install chromium
   ```

4. Start `TavernBoard.Api.exe` and `TavernBoard.Worker.exe`, each from its own folder. The API prints the dashboard address.

## Test

```powershell
dotnet test TavernBoard.sln
```

The SQL tests create and drop their own `TavernBoard_Test_<guid>` databases, on LocalDB or on the server in `TAVERN_TEST_CONNECTION`. They are skipped if neither is available. The Substack browser tests need Edge or Playwright's Chromium and are skipped without one.

For the dashboard, run `npm run lint`, `npm test` and `npm run build` in `src/TavernBoard.Web`.

## RSS discovery

The worker runs RSS discovery every 30 minutes through Hangfire. Add news sources on the dashboard's Sources page:

- **Type:** RSS, which also covers Atom feeds
- **Feed URL:** the address of the feed
- **Reliability:** Official only for feeds the publisher controls
- **Website URL:** the part of the site the source controls, such as `https://videos.example/@studio` on a shared host. The path is case-sensitive, and only pages below it count as that source

The worker removes tracking parameters from story links and skips stories it already has, by link or by a SHA-256 hash of the content. It retries temporary feed failures and logs feeds it can't reach.

## Coming soon

The dashboard's Coming soon page lists the unreleased RPGs on a Steam wishlist: when they come out, how combat works, whether you lead a party and whether you build a town. Set `Steam:WishlistId` in the worker to a 17-digit Steam ID to turn it on. Use the `Steam__WishlistId` environment variable, so your own ID doesn't end up in a commit. In Docker, use `STEAM_WISHLIST_ID` in `.env` instead. The wishlist has to be public.

Party size, recruiting and town building come from the Steam page. For well-known games that leave them out, they come from a list looked up by hand in `src/TavernBoard.Infrastructure/Steam/CheckedGame.cs`. Descriptions stay closed, and character totals the publisher doesn't advertise stay hidden, until you open them, to avoid spoilers. The source links in that list can contain spoilers.

The worker updates the list every hour, without AI or a Steam key. Hide the games you don't care about; they stay hidden after an update. The game art loads from Steam. The answers come from each game's store page and player tags, so a game that doesn't mention something shows "Not stated".

Two more pages cover games that are out. Just released has wishlisted RPGs and good matches from the last 90 days. Already out has older matches you may have missed. Wishlisted games are updated every hour with Coming soon, and the worker looks for new matches every six hours. It compares player tags with the RPGs you wishlisted or recommended in a public Steam review, and keeps the ones other players reviewed well. Games you already wishlisted, reviewed or hid are left out of the suggestions. Your Steam profile has to be public too, or the suggestions stop updating.

To leave out games you own too, create a free [Steam Web API key](https://steamcommunity.com/dev/apikey) and set it as the `Steam__ApiKey` environment variable for the worker. Keep it out of files you commit. If Steam refuses the key or hides the library, the suggestions stop updating and the worker logs a warning. Without a key, everything else works the same. The key only works with a worker you run outside Docker.

## AI configuration

The worker needs an AI to write articles. Without one, stories stay queued. Settings go in the worker's `appsettings.json` or in the environment, where `LocalAi:Model` is written `LocalAi__Model`. Keep keys in the environment. The worker in Docker doesn't get these settings, so run the worker on Windows to write articles.

| AI | Turn it on with | Cost |
|---|---|---|
| Google Gemini | `GEMINI_API_KEY` | Free tier, if the Google project has no billing account |
| Local model through [Ollama](https://ollama.com) | `LocalAi:Model`, such as `granite4.1:8b` | Free |
| OpenAI | `OPENAI_API_KEY` | Paid |

- **Both free ones set:** Gemini is used first. When it runs out or is down, the local model takes over, and Gemini is tried again after 10 minutes.
- **Any free one set:** OpenAI is not used, even if its key is there.
- **Models:** change them with `Gemini:Model` and `OpenAI:Model`. The defaults are `gemini-3.5-flash-lite` and `gpt-4.1-mini`. Ollama's address is `LocalAi:BaseUrl`.
- **Privacy:** Google may use what is sent on the free tier to improve its products. Only public posts and your watchlist are sent.

### What the free AIs write about

OpenAI searches the web to check a story. The free ones can't, so they only write from official posts: stories where every source is marked Official, that match your watchlist and are at most 14 days old. The AI labels each sentence of the post with the kind of news it holds, such as a release date or a hotfix. The app ranks them, leads with the biggest news, and only those sentences count as facts for the article. Stories that were already started can be older. Other stories stay in the news list, but don't become articles.

The app checks every AI response. The app, not the AI, decides whether a story is verified, using the reliability you gave each source on the Sources page. A story needs at least one official source, and every confirmed claim needs an official source or two independent reputable ones. Nothing marks a source as independent yet, so for now every confirmed claim needs an official one.

Configure `Editorial:MinimumRelevanceScore` and `Editorial:MinimumNewsworthinessScore` (both 0-100; defaults 70 and 65) to tune article eligibility. The AI chooses the kind of news and the app sets the newsworthiness score for it: with the defaults, new games, release dates, big updates, new languages and platforms, events and awards can become articles, while sales, merchandise, hotfixes and developer Q&As do not. The worker only drafts an article when the story is verified and both scores are high enough.

## Substack publishing

The worker checks for approved or draft verified articles every 15 minutes. Set `Substack:NewPostUrl` to the address of Substack's post editor. Keep `Substack:Headless` at `false`, the default, for the first run, so you can sign in in the browser window. It opens when an article is ready and closes after 60 seconds, and each timeout uses up one of the article's three attempts. Set `Substack:TimeoutSeconds` higher for that first run. The sign-in is kept in `%LOCALAPPDATA%\TavernBoard` unless you change it.

The worker uses Playwright's Chromium. When running from source, build first, then run `playwright.ps1 install chromium` from `src/TavernBoard.Worker/bin/Debug/net10.0`.

Publishing is blocked for non-verified articles, and articles stay queued while `Substack:NewPostUrl` is empty. An article only counts as published when a public post address (`/p/<slug>`) is found.

- A failure before the final publish click is retried, up to three attempts.
- An interrupted attempt, or any failure after the final click, is never retried. The article gets status `Failed` and the reason is in `Publications.LastError`.

To retry a `Failed` article, check on Substack that the post does not exist, then set `Articles.Status` back to `1` (`Approved`). If the post is there, set it to `3` (`Published`).

## License

The code is under the [MIT License](LICENSE). The Alegreya font has its own, the [SIL Open Font License](src/TavernBoard.Web/public/fonts/Alegreya-LICENSE.txt).

The forest art is from [SunnyLand Forest](https://opengameart.org/content/sunnyland-forest) by ansimuz, public domain (CC0). The [crew sprites](docs/crew/README.md) are original art under the MIT License. The characters belong to their game publishers.
