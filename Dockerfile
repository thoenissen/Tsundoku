FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Restore in a separate layer so that it is cached until a project or package version changes.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Tsundoku.Client/Tsundoku.Client.csproj src/Tsundoku.Client/
COPY src/Tsundoku.Data/Tsundoku.Data.csproj src/Tsundoku.Data/
COPY src/Tsundoku.Server/Tsundoku.Server.csproj src/Tsundoku.Server/
COPY src/Tsundoku.Shared/Tsundoku.Shared.csproj src/Tsundoku.Shared/
RUN dotnet restore src/Tsundoku.Server/Tsundoku.Server.csproj

COPY src/ src/
RUN dotnet publish src/Tsundoku.Server/Tsundoku.Server.csproj \
    --configuration Release \
    --no-restore \
    --output /app \
    -p:UseAppHost=false

# The "extra" variant contains ICU and tzdata, which localization and time zone support require.
FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute-chiseled-extra AS final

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

ENTRYPOINT ["dotnet", "Tsundoku.Server.dll"]
