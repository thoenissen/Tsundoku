FROM mcr.microsoft.com/dotnet/sdk:11.0@sha256:2a660309f71c98a08ed4f643fa97af262918c1ceb692121c05b08ad9b5e36e01 AS build
WORKDIR /src

# Restore in a separate layer so that it is cached until a project or package version changes.
# There is no BuildKit cache mount for the NuGet packages: the image test builds this Dockerfile through the
# Docker Engine API, which does not support BuildKit-only instructions.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/Tsundoku.Client/Tsundoku.Client.csproj src/Tsundoku.Client/
COPY src/Tsundoku.Data/Tsundoku.Data.csproj src/Tsundoku.Data/
COPY src/Tsundoku.Server/Tsundoku.Server.csproj src/Tsundoku.Server/
COPY src/Tsundoku.Shared/Tsundoku.Shared.csproj src/Tsundoku.Shared/
RUN dotnet restore src/Tsundoku.Server/Tsundoku.Server.csproj

COPY .editorconfig ./
COPY src/ src/
RUN dotnet publish src/Tsundoku.Server/Tsundoku.Server.csproj \
    --configuration Release \
    --no-restore \
    --output /app \
    -p:UseAppHost=false

# The "extra" variant contains ICU and tzdata, which localization and time zone support require.
FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute-chiseled-extra@sha256:62902a8f21a98ade71a906ba685357939da9c385528ca7b36a3708f04e676e7f AS final

ARG VERSION=dev
ARG REVISION=unknown

LABEL org.opencontainers.image.title="Tsundoku" \
      org.opencontainers.image.description="Self-hosted PWA for tracking a shared manga and light novel collection" \
      org.opencontainers.image.source="https://github.com/thoenissen/Tsundoku" \
      org.opencontainers.image.licenses="MIT" \
      org.opencontainers.image.version="${VERSION}" \
      org.opencontainers.image.revision="${REVISION}"

ENV ASPNETCORE_HTTP_PORTS=8080

WORKDIR /app
COPY --from=build /app ./

USER $APP_UID
EXPOSE 8080

# No HEALTHCHECK on purpose: the chiseled image contains neither a shell nor curl. The /health endpoint is meant
# for the reverse proxy and external monitoring.
ENTRYPOINT ["dotnet", "Tsundoku.Server.dll"]
