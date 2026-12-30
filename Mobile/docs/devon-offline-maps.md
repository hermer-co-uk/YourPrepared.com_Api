# Devon regional map test

The development machine has a verified Protomaps regional extract at `data/maps/devon.pmtiles`, plus its `catalogue.json` descriptor. These downloaded files are ignored by Git and must be generated or copied separately on another machine. The initial pack is 32,577,913 bytes (about 32.6 MB), zooms 0–13, from basemap build 4.15.2 dated 2026-11-27.

Coverage is the rectangle west -4.8, south 50.15, east -2.85, north 51.3. It includes Devon and nearby land/coast; it is not a precise county-boundary cutout.

## Extract again on Windows

From the solution folder:

```powershell
./scripts/Get-DevonMap.ps1
```

The script installs the pinned official Windows x64 PMTiles CLI (v1.31.2) under `.tools`, finds the current daily build, and extracts only the region directly from the remote archive. It runs `pmtiles verify`, computes SHA-256, then publishes the archive and map descriptor. It does not download the whole planet.

For a more detailed replacement (larger download):

```powershell
./scripts/Get-DevonMap.ps1 -MaxZoom 15 -ReplaceExisting
```

Later, once you have downloaded a planet archive locally, use that as the source:

```powershell
./scripts/Get-DevonMap.ps1 -Source 'D:/Maps/planet.pmtiles' -MaxZoom 15 -ReplaceExisting
```

The underlying CLI operation is:

```text
pmtiles extract INPUT.pmtiles devon.pmtiles --bbox=-4.8,50.15,-2.85,51.3 --maxzoom=13
pmtiles verify devon.pmtiles
```

The script refuses to replace an existing Devon pack unless requested. A failed extract does not replace the active file. Cancelled/failed extraction files may remain as `*.partial.pmtiles`; the server ignores them. Regional extraction can include edge tiles outside the rectangle.

## Host in the API

Stop debugging and start Docker Compose again after this change. The API now mounts `./data/maps` read-only at `/data/maps`. Set `MAPS_DIRECTORY` in your local Compose environment to mount another host folder. The API reads that directory through `Maps__Directory`.

Native execution defaults to `data/maps` beside the API project; override `Maps__Directory` for another location. Map archives and `.tools` are excluded from Git and Docker build contexts. The Mongo/server reset endpoint does not remove these external files.

Administration > Offline maps lists available packs. `GET /api/maps` advertises installed regions to authenticated app users. `GET`/`HEAD /api/maps/devon/download` serves the raw PMTiles file with byte-range support. Serving raw files this way enables phone downloads; `pmtiles serve` instead exposes a tile API and does not serve raw archive downloads.

## Mobile wizard

After joining/creating a household, the map-download step offers the server's regions, file size/detail, download progress, cancellation and skip. The phone verifies the advertised size, PMTiles v3 signature and SHA-256 before publishing its local copy. Partial or corrupt downloads are removed. Restarting a cancelled download currently starts again rather than resuming.

In Debug, the map wizard uses the clearly marked test point latitude 50.72, longitude -3.53, inside Devon. It selects a covering pack locally. It does not request device GPS permission or send a coordinate to the API. Release builds do not enable the mock point. Real location permission and region suggestions remain a later step.

Settings > Offline maps reopens the step. Downloaded packs remain stored locally and can be listed while offline. App reset cancels any active map download and removes phone copies under `local-resources/maps`; it leaves the server archive intact.

This step downloads and stores the basemap. It does not yet render an interactive/offline map or provide routing. A complete offline viewer will also need local styles, glyphs/fonts and sprites; offline routing needs separate routing data.

## References

- https://docs.protomaps.com/pmtiles/cli#extract
- https://docs.protomaps.com/basemaps/downloads
- https://maps.protomaps.com/builds/
- https://github.com/protomaps/go-pmtiles/releases/tag/v1.31.2

Protomaps basemap data is derived from OpenStreetMap. Retain OpenStreetMap contributor attribution when displaying the map.

