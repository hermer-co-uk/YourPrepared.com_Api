# Product catalogue installation

The API and Mongo images ship without Open Food Facts data. Mongo persists downloaded catalogue data in the Compose `mongo_data` volume independently of application images.

1. Start the API with Docker Compose and sign in as the server administrator.
2. Open Administration > Install catalogue.
3. Use the prefilled Open Food Facts download URL, or provide another HTTP/HTTPS URL serving a gzip-compressed mongodump archive containing `off.products`.
4. Select Install catalogue. Keep the API running; you can leave the page and return to view progress.
5. After completion, barcode lookup and `/api/capabilities` use the installed catalogue.

The same page offers Update catalogue after installation. Updates download and restore into `off.products_import`, validate products and build a barcode index, then rename the collection over `off.products`. A failed download or restore leaves the active collection unchanged. Temporary download files and staging data are removed after the job ends. An interrupted job is reported after restart and must be retried. Imports do not resume partial downloads.

Plan disk space for the compressed archive, the new restored database and, during an update, the old catalogue. Downloads and imports can take a long time. The UI shows downloaded bytes and the current phase. Catalogue installation is optional and can be revisited later.

Administrator APIs:

- `GET /api/admin/catalogue`: current job status, progress and last successful import time.
- `POST /api/admin/catalogue/import`: JSON `{ "downloadUrl": "https://..." }`; returns 202, or 409 while a job is running. Browser cookie sessions require an antiforgery token; mobile clients can use an administrator bearer token.

Import status is stored in `prepper.metadata`. The current worker supports one API instance per installation. A server restart interrupts imports; accounts, household data, stock and manually entered products remain separate in `prepper`.

The supplied Dockerfile includes `mongorestore` and its runtime dependencies in the base stage used by Visual Studio fast debugging and production. For native execution outside Docker, install MongoDB Database Tools and put `mongorestore` on PATH (or set `Catalogue__RestoreExecutable` to its path). Mongo configuration uses `Mongo__Host`, optional `Mongo__Port`, and `PrepperMongoPassword`.

For a disconnected installation, serve a pre-downloaded archive over HTTP on the local network, or restore it into `off.products` using MongoDB Database Tools before disconnecting.

Product data: Open Food Facts, https://world.openfoodfacts.org/ . Database license: Open Database License, https://opendatacommons.org/licenses/odbl/1-0/ .
