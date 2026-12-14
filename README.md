# Tsundoku

> **Tsundoku** (積ん読): the Japanese word for acquiring books and letting them pile up unread.

Tsundoku is a self-hosted progressive web app for tracking a shared manga and light novel collection, volume by volume.

> [!NOTE]
> Tsundoku is in early development. Nothing is usable yet; see the [milestones](https://github.com/thoenissen/Tsundoku/milestones) for progress.

## Features

- **Per-volume tracking**: every volume has its own status (not owned, wishlist, ordered, received). Pre-orders are recognized automatically from the release date.
- **Orders**: record orders with shop, link, price and expected delivery date; one order can contain volumes from several series.
- **AniList integration**: create series from AniList and see, for every user, which volumes have already been read.
- **Barcode scanning**: scan the ISBN with your phone camera to mark a volume as received, or to check in a store whether you already own it.
- **Offline support**: the collection, scanning and status changes keep working without a connection and are synchronized later.
- **Notifications**: Web Push reminders for releases, overdue deliveries and newly announced volumes.
- **Shared collection**: several users manage one collection, each with their own reading progress.
- **Multilingual**: English and German.

## Technology

- .NET 11, ASP.NET Core, Blazor WebAssembly (PWA)
- PostgreSQL with Entity Framework Core
- Keycloak (OpenID Connect) for authentication
- Docker image published to GitHub Container Registry

## Documentation

- [Project concept](docs/concept.md): scope, architecture, data model and implementation plan

## Deployment

Deployment documentation will follow. In short: Tsundoku runs as a single Docker container behind a TLS-terminating reverse proxy and requires only a PostgreSQL connection string. Everything else is configured in the app's first-run setup wizard.

## Configuration

Configuration documentation will follow.

## Contributing

Development conventions for contributors and coding agents are described in [AGENTS.md](AGENTS.md).

## License

Tsundoku is licensed under the [MIT License](LICENSE).
