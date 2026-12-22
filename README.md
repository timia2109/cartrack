# CarTrack

**A self-hosted home for your personal vehicle history.**

CarTrack helps you remember the vehicles you have driven, owned, leased, or rented over the years. Record everything from a single test drive to years of ownership, keep track of changing license plates, and discover patterns in your vehicle history through personal statistics.

Designed for car enthusiasts and anyone who wants to document their automotive experiences, CarTrack combines a searchable vehicle catalog with a private garage and history. You host the application, manage access through Keycloak, and keep your data in your own PostgreSQL database.

**Open source · Self-hosted · Multi-user · English and German**

## Features

- **Personal garage and timeline** — organize current and former vehicles, ownership periods, drives, and odometer readings. Multiple drives can belong to the same vehicle.
- **Local vehicle catalog** — search manufacturers, models, model years, generations, facelifts, and aliases. The catalog is automatically updated from [MeterApp Vehicle DB](https://github.com/MeterApp/vehicle-db). Manual vehicle entries are always possible.
- **Flexible vehicle profiles** — record VINs, technical specifications, powertrains, colors, and other details as you learn them. Historical dates can be entered as a year, month, or exact day.
- **License plate history** — record observations during drives and confirmed plate assignments over time, including changes between vehicles.
- **Personal statistics** — explore ownership duration, vehicles driven, distances, records, and annual trends. Personally recorded driving distance and vehicle mileage are calculated separately.
- **Shared vehicles and drives** — invite registered CarTrack users to share ownership or assign an individual drive. Shared vehicle details and mileage are available to active co-owners. Each driver's personal history stays with that driver.
- **Vehicle odometer history** — record timestamped odometer measurements from the detail page or through a personal API key, independently of personal driving distance.
- **Portable vehicle profiles** — export or import a versioned ZIP with the profile, technical data, licensed images and optional VIN and plate assignments.
- **Photo galleries** — upload JPEG, PNG, WebP, or HEIC photos, select a main image, or choose an attributed Wikimedia model image. Images are optimized and stored locally, with embedded EXIF metadata removed.
- **Private recycle bin** — restore accidentally deleted records within a configurable retention period, with conflict checks before restoration.
- **Responsive interface** — use CarTrack on desktop, tablet, or smartphone with light and dark themes and per-user language preferences.
- **Administration** — monitor system health, manage catalog imports, and inspect import history and application version. User and role administration stays in Keycloak.

## Architecture

CarTrack is a modular monolith. ASP.NET Core serves the API and the compiled React application, runs database migrations at startup, and updates the catalog through an integrated background service. All application data, including images and session storage, lives in a single PostgreSQL database.

| Component | Technology |
| --- | --- |
| Backend | .NET 10, ASP.NET Core Minimal APIs, EF Core |
| Frontend | React, TypeScript, Bun, Tailwind CSS, daisyUI |
| Database | PostgreSQL 16 |
| Authentication | Keycloak, OpenID Connect, server-side cookie sessions |
| Vehicle catalog | MeterApp Vehicle DB with transactional delta imports |
| Images | libvips, HEIC decoding, local WebP storage |
| Deployment | One CarTrack Docker image for Linux AMD64 and ARM64 |

Personal vehicle records are scoped to the authenticated user, including administrators. Accepted invitations grant explicitly defined access to shared records. Browser authentication tokens remain on the server. VINs and license plates are searched locally, while optional Wikimedia searches use public catalog information. The local catalog and stored photos remain usable when their upstream data or image providers are unavailable.

## Get started

### Requirements

- Docker with Docker Compose v2.
- An existing Keycloak realm reachable by the application and your browser.
- PostgreSQL 16, either provisioned separately or started by the standalone Compose configuration.
- For production, an HTTPS origin and a reverse proxy.

The repository provides three Compose configurations:

| Compose file | Database | Intended use |
| --- | --- | --- |
| [`compose.test.yaml`](compose.test.yaml) | A dedicated test database | Local preview built directly from the source checkout |
| [`compose.standalone.yaml`](compose.standalone.yaml) | A bundled PostgreSQL instance | Self-contained application and database deployment |
| [`compose.yaml`](compose.yaml) | An existing PostgreSQL instance | Integration with existing infrastructure |

Every configuration uses an external Keycloak instance. CarTrack itself runs in one application container.

### 1. Configure Keycloak

Create a confidential OpenID Connect client in your realm, for example `cartrack-dev` for local development or `cartrack` for production.

1. Enable **Client authentication** and **Standard flow**, and configure PKCE with `S256`. Disable implicit flow, direct access grants, and service accounts.
2. Register the exact login and logout redirect URIs for the public origin of your installation. For the default local preview, use `http://127.0.0.1:8080/signin-oidc` and `http://127.0.0.1:8080/signout-callback-oidc`.
3. Create two **client roles**, `user` and `admin`. Assign `user` to every person allowed to sign in, and `admin` additionally to administrators.
4. Open the client's dedicated scope and add an **Audience** protocol mapper. Set **Included Client Audience** to the CarTrack client ID, enable **Add to access token**, and disable **Add to ID token**. Keep the standard `roles` client scope enabled. The access token must contain the client ID in `aud`, the matching client ID in `azp`, and the assigned roles in `resource_access.<client-id>.roles`.
5. Copy the client secret into your local environment configuration. Set the authority to the HTTPS realm issuer, for example `https://auth.example.com/realms/example`.

### 2. Run a local preview

From the repository root, copy the example configuration:

```sh
cp .env.test.example .env.test
```

In `.env.test`, set separate randomly generated values for `CARTRACK_TEST_BOOTSTRAP_PASSWORD` and `CARTRACK_TEST_DB_PASSWORD`, and configure your Keycloak client:

```dotenv
CARTRACK_TEST_KEYCLOAK_AUTHORITY=https://auth.example.com/realms/example
CARTRACK_TEST_KEYCLOAK_CLIENT_ID=cartrack-dev
CARTRACK_TEST_KEYCLOAK_CLIENT_SECRET=
CARTRACK_TEST_HTTP_PORT=8080
```

Fill in the client secret locally. Keep `.env.test` private.

```sh
docker compose -p cartrack-test --env-file .env.test -f compose.test.yaml up --build -d --wait
```

Open [http://127.0.0.1:8080](http://127.0.0.1:8080) in your browser and sign in with a Keycloak account that has the CarTrack `user` client role. CarTrack applies database migrations automatically and begins its initial catalog import in the background. You can manually record vehicles while the catalog is being prepared.

To stop the preview while preserving its database volume:

```sh
docker compose -p cartrack-test --env-file .env.test -f compose.test.yaml down
```

### Install on an iPhone

Open the HTTPS address of your CarTrack installation in Safari. From the Share menu, choose **Add to Home Screen**, enable **Open as Web App** if the option appears, and tap **Add**. Launch CarTrack from the new home-screen icon and sign in through Keycloak. The installed web app requires a connection to the CarTrack server.

### 3. Deploy your own instance

For production, copy [`.env.example`](.env.example) to `.env`. Set the public HTTPS origin, production Keycloak client, database settings, and trusted reverse proxy IP or network as described in the configuration template.

Select a versioned CarTrack image through `CARTRACK_IMAGE`, for example `ghcr.io/timia2109/cartrack:1.0.0`. The release workflow publishes images to `ghcr.io/timia2109/cartrack` after successful CI. A push to `main` can publish the `edge` development image, while explicit `vX.Y.Z` Git tags produce versioned releases. You can also build from the source checkout and set `CARTRACK_IMAGE=cartrack:local`:

```sh
docker build -t cartrack:local .
```

Choose one production configuration:

**Standalone PostgreSQL** — set separate random `CARTRACK_BOOTSTRAP_PASSWORD` and `CARTRACK_DB_PASSWORD` values in `.env`, then run:

```sh
docker compose -p cartrack --env-file .env -f compose.standalone.yaml up -d --wait
```

**Existing PostgreSQL** — create a database and dedicated application login role without superuser, database creation, or role management privileges. Grant the role database `CONNECT` and `TEMPORARY` privileges and schema `public` `USAGE` and `CREATE` privileges. Configure `ConnectionStrings__CarTrack` and, if desired, `PGPASSWORD` in `.env`, then run:

```sh
docker compose -p cartrack --env-file .env -f compose.yaml up -d --wait
```

The application needs only its internal HTTP port (8080 by default), with HTTPS handled by your reverse proxy. The health endpoints `/health/live` and `/health/ready` report process liveness and database readiness respectively.

### Configuration and backups

| Setting | Default or purpose |
| --- | --- |
| `App__TimeZone` | `Europe/Berlin` |
| `CatalogSync__Interval` | 24 hours |
| `RecycleBin__RetentionDays` | 30 days |
| `VehicleImages__MaxUploadBytes` | 20 MB per image |
| `VehicleImages__MaxImagesPerVehicle` | 20 images |
| `VehicleImages__WikimediaContact` | Public operator contact address or website; enables optional Wikimedia search |
| `Telemetry__OtlpMetricsEndpoint` | Optional OTLP/HTTP metrics destination |

Back up the PostgreSQL database before upgrading. It contains the private records, image data, catalog, and authentication key material. Protect backups, verify restoration against a separate database, and invalidate restored sessions and revoke restored API keys before serving traffic. For additional configuration, operational procedures, and rollback instructions, see the [deployment guide](docs/DELIVERY.md).

## Personal API and profile exchange

Open the API reference at `/scalar` or download the OpenAPI definition at `/openapi/v1.json` on your installation. Both routes are publicly accessible. Sign in to CarTrack and create a personal API key in Settings. Copy the secret when it is first displayed, and send it as a Bearer credential for personal operations:

```sh
curl -H "Authorization: Bearer ${CARTRACK_API_KEY}" https://cartrack.example.invalid/api/v1/me
```

API keys remain valid independently of Keycloak sessions and account status until revoked or expired. Administrative functions and API key management require a regular browser session. Browser session writes also require a CSRF token from `/auth/csrf`. Scalar uses the locally hosted API definition and does not persist entered authentication credentials.

Vehicle profiles can be exported as ZIP archives from a vehicle detail page. VIN and license plate assignments are optional export fields. Import the archive from the vehicle overview on the same or another installation to create a new vehicle. Images, technical details and license attribution travel with the profile. Personal notes, nicknames, driving events, ownership periods and odometer history are excluded. The format is versioned, and conflicts such as duplicate VINs abort the import.

The odometer API also supports `GET` and `POST /api/v1/vehicles/{vehicleId}/odometer` to read the vehicle's latest determinable odometer value and submit a measurement. See the API reference for request fields and response schemas.

## Development

The project pins the required .NET SDK in [`global.json`](global.json) and uses Bun 1.4.4. For local development outside Docker, provision PostgreSQL 16 and configure `ConnectionStrings__CarTrack`, the three `Authentication__*` settings from `.env.example`, and `App__PublicUrl` in your local environment. Native photo processing requires the libvips command-line tools and a HEIC decoder on the host.

Build the frontend and backend:

```sh
cd src/CarTrack.Web
bun install --frozen-lockfile
bun run typecheck
bun test
bun run build
cd ../..

dotnet restore CarTrack.slnx --locked-mode
dotnet build CarTrack.slnx --no-restore
```

Start the ASP.NET Core host:

```sh
ASPNETCORE_ENVIRONMENT=Development App__PublicUrl=http://127.0.0.1:8080 \
  dotnet run --project src/CarTrack.Api --no-build -- --urls http://127.0.0.1:8080
```

For frontend development with the Bun dev server, run the backend with `App__PublicUrl=http://127.0.0.1:3000`, then run `bun run dev` in `src/CarTrack.Web`. Register the corresponding port 3000 callback URLs in Keycloak. The development proxy forwards API, authentication, and health requests to the local backend.

### Tests

The solution includes unit tests, real PostgreSQL integration tests, API tests with an isolated Keycloak instance, and Playwright Chromium browser tests. Tests use disposable containers and fictional personal records.

After building the frontend and backend in Release configuration, install the pinned Playwright Chromium browser and run the test suite:

```sh
(cd src/CarTrack.Web && bun install --frozen-lockfile && bun run build)
dotnet restore CarTrack.slnx --locked-mode
dotnet build CarTrack.slnx --no-restore -c Release
pwsh tests/CarTrack.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium --only-shell
dotnet test --solution CarTrack.slnx --no-build -c Release
```

On Linux, use `--with-deps` during browser installation if the browser's system dependencies are missing. Docker is required for the container-based tests. For additional acceptance checks, build a local application image and set `CARTRACK_TEST_APP_IMAGE`; provide verified MeterApp reference snapshots through `CARTRACK_TEST_METERAPP_SNAPSHOT` and `CARTRACK_TEST_METERAPP_PREVIOUS_SNAPSHOT`. The [CI workflow](.github/workflows/ci.yml) contains the full reproducible test procedure.

The MVP was accepted after a local verification run of 347 .NET tests, including the Chromium tests, and 33 frontend tests. Additional checks verified Linux AMD64 and ARM64 container builds, all three Compose configurations, PostgreSQL backup and recovery, account isolation, and the agreed performance targets.

## Documentation

The original design and implementation records are written in German.

- [Product specification](docs/PRODUCT.md) — features, business rules, and acceptance criteria.
- [Post-1.0 requirements and acceptance criteria](docs/POST-MVP.md) — dashboard license plates, personal API keys, OpenAPI and Scalar, vehicle profile exchange, sharing, technical catalog enrichment, branding, and iPhone home-screen installation. The [progress log](docs/PROGRESS.md) records the verified implementation and remaining acceptance checks.
- [Vehicle profile exchange format](docs/PROFILE-EXCHANGE.md) — versioned ZIP structure, optional sensitive fields, and import limits.
- [Architecture](docs/ARCHITECTURE.md) and [data model](docs/DATA-MODEL.md) — application structure and persistence.
- [Catalog synchronization](docs/CATALOG-SYNC.md) — vehicle data, imports, and source handling.
- [Deployment and operations](docs/DELIVERY.md) — configuration, Keycloak, installation, upgrades, and backups.
- [Implementation decisions](docs/IMPLEMENTATION-DECISIONS.md) and [project progress](docs/PROGRESS.md) — design choices, implementation history, and test evidence.
- [Performance measurements](docs/PERFORMANCE.md) — methodology and measured results.

## License and attribution

CarTrack's source code is licensed under the [MIT License](LICENSE). See [Third-party notices](THIRD-PARTY-NOTICES.md) for the licenses of bundled dependencies and native runtime components.

The vehicle catalog is based on [MeterApp Vehicle DB](https://github.com/MeterApp/vehicle-db) by MeterApp and its contributors. The MeterApp data compilation is licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The original records are subject to their respective source licenses and attribution requirements, as documented in [MeterApp's DATA-LICENSE.md](https://github.com/MeterApp/vehicle-db/blob/v2.155.0/DATA-LICENSE.md). CarTrack imports and normalizes these records locally and links the source conditions of the applied catalog release within the application.

Selected Wikimedia images retain their individual attribution and licenses. Manufacturer names, models, and trademarks belong to their respective owners; their use in CarTrack identifies the relevant vehicles and does not imply affiliation or endorsement.
