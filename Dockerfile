# syntax=docker/dockerfile:1

FROM node:26-alpine AS web-build
WORKDIR /src/Washabi.Web
COPY src/Washabi.Web/package.json src/Washabi.Web/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY src/Washabi.Web ./
RUN npm run build

# Keep both images in sync with TargetFramework (net10.0). The runtime image
# must contain the matching .NET major version: the app does not roll forward
# across major versions by default.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS server-build
WORKDIR /src
COPY Directory.Build.props ./
COPY src/Washabi.Shared/Washabi.Shared.csproj src/Washabi.Shared/
COPY src/Washabi.Server/Washabi.Server.csproj src/Washabi.Server/
RUN dotnet restore src/Washabi.Server/Washabi.Server.csproj
COPY src/Washabi.Shared src/Washabi.Shared/
COPY src/Washabi.Server src/Washabi.Server/
COPY --from=web-build /src/Washabi.Server/wwwroot src/Washabi.Server/wwwroot/
RUN dotnet publish src/Washabi.Server/Washabi.Server.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
ARG VERSION=dev
LABEL org.opencontainers.image.title="Washabi" \
      org.opencontainers.image.version="${VERSION}" \
      org.opencontainers.image.source="https://github.com/Zeemee7/washabi-ng"
ENV WASHABI_VERSION="${VERSION}" \
    WASHABI_DATA_DIR="/data" \
    ASPNETCORE_URLS="http://+:8080" \
    DOTNET_EnableDiagnostics="0"
WORKDIR /app
COPY --from=server-build /app/publish ./
RUN mkdir -p /data && chown -R "${APP_UID}:${APP_UID}" /data
USER ${APP_UID}
VOLUME ["/data"]
EXPOSE 8080
ENTRYPOINT ["dotnet", "Washabi.Server.dll"]
