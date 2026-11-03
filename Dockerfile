FROM node:22-bookworm-slim AS frontend
WORKDIR /build/web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0.403 AS backend
WORKDIR /build
COPY global.json Directory.Build.props ./
COPY src/ src/
RUN dotnet restore src/CatalogZip.Api/CatalogZip.Api.csproj --locked-mode
RUN dotnet publish src/CatalogZip.Api/CatalogZip.Api.csproj -c Release --no-restore -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=backend /out/ ./
COPY --from=frontend /build/web/dist/ ./wwwroot/
RUN mkdir -p /var/lib/framepack && chown 1654:1654 /var/lib/framepack && chmod 700 /var/lib/framepack
USER 1654:1654
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "CatalogZip.Api.dll", "--webroot", "/app/wwwroot"]
