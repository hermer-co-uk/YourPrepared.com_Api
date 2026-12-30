# YourPrepared.com

An Android MAUI application, ASP.NET Core API, shared models and supporting website for household preparedness and inventory.

## Work on another machine

1. Clone this repository, or pull its latest commits before starting work.
2. Install Visual Studio with .NET 10, the MAUI/Android workloads and Docker Compose tooling. Install Docker Desktop for the local API/Mongo stack.
3. Copy `.env.example` to `.env` and set `PrepperMongoPassword` privately. Compose uses this to initialise a new Mongo volume. Changing the variable later does not change an existing Mongo user's password.
4. Open `Api.slnx` for the API and Docker Compose, `Mobile.slnx` for the Android app, or `Website.slnx` for the website. Restore NuGet packages on the new machine.
5. Run the Compose project in Visual Studio, or use `docker compose up --build -d`. The development API is published on port 5077; Mongo Compass can reach the local Mongo instance on `localhost:27018`.
6. Configure the server through its administration pages. Connect the phone using an invitation. The phone must use an API address reachable from its network.

Commit changes and push to GitHub when finishing on one machine. Pull those commits before continuing on the other. Each machine keeps its own `.env`, user secrets, Android SDK configuration, signing keys and IDE state.

## What Git shares

Application and test source, shared models, solution/project files, Docker build/Compose definitions, scripts, fonts/icons, saved Stitch designs, flow diagrams and documentation are included.

Build output, editor state, private credentials/signing keys, downloaded tools, map archives, database files, backups and phone-local data are excluded. Synthetic passwords/PINs/API-key strings in test fixtures are test inputs rather than deployment credentials.

Docker's named Mongo volume belongs to the Docker installation on that machine; cloning or pulling this repository does not copy the database. To use the same live data from both development machines, point them at the same API/server. To use independent local stacks, initialise/import data separately. Keep database transfers outside Git.

Maps are optional for development. Run `./scripts/Get-DevonMap.ps1` to regenerate the local Devon extract and its manifest under the ignored `data/maps` directory. The script downloads the pinned PMTiles tool into the ignored `.tools` directory. Product catalogue installation is available through API administration.

## Project guides

- [Mobile development and screen file map](Mobile/README.md)
- [Navigation flow](Mobile/docs/navigation-flow.mmd)
- [Application plan](Mobile/docs/application-plan.md)
- [Stitch design specification](Mobile/docs/stitch-design-spec.md)
- [API administration](API/ADMINISTRATION.md)
- [Product catalogue setup](API/CATALOGUE.md)
- [Offline regional maps](Mobile/docs/devon-offline-maps.md)
- [Cash permissions and offline PINs](Mobile/docs/cash.md)

## Checks

From the repository root:

```powershell
dotnet build API/API.csproj
dotnet run --project Mobile.Tests/Mobile.Tests.csproj
dotnet build Mobile/Mobile.csproj -t:Compile -f net10.0-android -p:TargetFrameworks=net10.0-android --no-restore
```

The mobile Compile target checks Android code without producing an APK. Mongo/API integration checks require an isolated test database; the catalogue checks also require MongoDB Database Tools (`mongodump`/`mongorestore`).
