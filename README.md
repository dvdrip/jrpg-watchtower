# Tavern Board

Tavern Board is a self-hosted .NET and React app for following RPGs: JRPGs, CRPGs, indie RPGs and whatever else you like. It shows which games on your Steam wishlist are coming and when, suggests released ones you may have missed, and collects RPG news.

## Status

The game pages, news feeds, dashboard and Docker setup are built. Automated tests cover the code, and CI starts the Docker setup on every pull request. There is no release yet.

### Not tested yet

- The release workflow on GitHub
- Docker starting the app again after a PC restart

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
- If you keep worker settings in user secrets, add them again with `dotnet user-secrets`.

### Updating to v0.6

v0.6 no longer writes or publishes articles, and its database update permanently deletes any that were saved. Collected news stays.

1. Back up the database if you want to keep the articles.
2. Stop the API and every worker. In Docker, run `docker compose down`.
3. Update the code, update the database, then start the app again. In Docker, `docker compose up -d --build` does the last two.

You can also delete the old Substack sign-in, `%LOCALAPPDATA%\TavernBoard\substack-chromium`, and any AI keys you no longer use.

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

The worker runs too and checks for news and games. For the game pages, set `STEAM_WISHLIST_ID` in `.env`. It is the only worker setting Docker passes on, so this worker can't use a Steam key. To use one, stop it with `docker compose stop worker` and run the worker on Windows with the `tavern_app` connection string above. That worker doesn't read `.env`, so set `Steam__WishlistId` for it too, or the game pages stop updating. Stop the Docker worker again after each `docker compose up`, because the two workers would share the same jobs.

The app starts again whenever Docker does. To stop it until you start it yourself, run `docker compose stop`.

The database starts empty and doesn't include your LocalDB data. It is kept in a Docker volume: `docker compose down` keeps it, and `docker compose down -v` deletes it. The ports only answer on this PC. If something already uses 1433 or 8080, change the first port number in `compose.yaml`.

## Run a release

Each release has three zips for 64-bit Windows: `api`, `worker` and `database`. They need the ASP.NET Core 10 runtime.

1. Unzip each into its own folder. If you don't use the default LocalDB, set `ConnectionStrings:TavernBoard` in the `appsettings.json` of all three.
2. Run `migrate.exe` in the database folder. Do this again after each update.
3. Start `TavernBoard.Api.exe` and `TavernBoard.Worker.exe`, each from its own folder. The API prints the dashboard address.

## Test

```powershell
dotnet test TavernBoard.sln
```

The SQL tests create and drop their own `TavernBoard_Test_<guid>` databases, on LocalDB or on the server in `TAVERN_TEST_CONNECTION`. They are skipped if neither is available.

For the dashboard, run `npm run lint`, `npm test` and `npm run build` in `src/TavernBoard.Web`.

## RSS discovery

The worker runs RSS discovery every 30 minutes through Hangfire. Add news sources on the dashboard's Sources page:

- **Type:** RSS, which also covers Atom feeds
- **Feed URL:** the address of the feed
- **Reliability:** Official only for feeds the publisher controls
- **Website URL:** the site's address

The worker removes tracking parameters from story links and skips stories it already has, by link or by a SHA-256 hash of the content. It retries temporary feed failures and logs feeds it can't reach.

## Coming soon

The dashboard's Coming soon page lists the unreleased RPGs on a Steam wishlist: when they come out, how combat works, whether you lead a party and whether you build a town. Set `Steam:WishlistId` in the worker to a 17-digit Steam ID to turn it on. Use the `Steam__WishlistId` environment variable, so your own ID doesn't end up in a commit. In Docker, use `STEAM_WISHLIST_ID` in `.env` instead. The wishlist has to be public.

Party size, recruiting and town building come from the Steam page. For well-known games that leave them out, they come from a list looked up by hand in `src/TavernBoard.Infrastructure/Steam/CheckedGame.cs`. Descriptions stay closed, and character totals the publisher doesn't advertise stay hidden, until you open them, to avoid spoilers. The source links in that list can contain spoilers.

The worker updates the list every hour, without a Steam key. When a game gets a date, moves, loses its date or comes out, a story about it appears in News, also under **My games only**. Hide the games you don't care about: they stay hidden after an update and get no stories. A game that leaves Early Access gets no second story. The game art loads from Steam. The answers come from each game's store page and player tags, so a game that doesn't mention something shows "Not stated".

Two more pages cover games that are out. Just released has wishlisted RPGs and good matches from the last 90 days. Already out has older matches you may have missed. Wishlisted games are updated every hour with Coming soon, and the worker looks for new matches every six hours. It compares player tags with the RPGs you wishlisted or recommended in a public Steam review, and keeps the ones other players reviewed well. Games you already wishlisted, reviewed or hid are left out of the suggestions. Your Steam profile has to be public too, or the suggestions stop updating.

To leave out games you own too, create a free [Steam Web API key](https://steamcommunity.com/dev/apikey) and set it as the `Steam__ApiKey` environment variable for the worker. Keep it out of files you commit. If Steam refuses the key or hides the library, the suggestions stop updating and the worker logs a warning. Without a key, everything else works the same. The key only works with a worker you run outside Docker.

## License

The code is under the [MIT License](LICENSE). The Alegreya font has its own, the [SIL Open Font License](src/TavernBoard.Web/public/fonts/Alegreya-LICENSE.txt).

The forest art is from [SunnyLand Forest](https://opengameart.org/content/sunnyland-forest) by ansimuz, public domain (CC0). The [crew sprites](docs/crew/README.md) are original art under the MIT License. The characters belong to their game publishers.
