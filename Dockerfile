# syntax=docker/dockerfile:1

# ---- Frontend: build the React app ----
FROM node:22-alpine AS frontend
WORKDIR /src/frontend
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

# ---- Backend: restore, build and publish the API ----
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS backend
WORKDIR /src
COPY global.json Directory.Build.props .editorconfig StickerParty.sln ./
COPY backend/src/StickerParty.Domain/StickerParty.Domain.csproj backend/src/StickerParty.Domain/
COPY backend/src/StickerParty.Infrastructure/StickerParty.Infrastructure.csproj backend/src/StickerParty.Infrastructure/
COPY backend/src/StickerParty.Api/StickerParty.Api.csproj backend/src/StickerParty.Api/
RUN dotnet restore backend/src/StickerParty.Api/StickerParty.Api.csproj
COPY backend/src/ backend/src/
RUN dotnet publish backend/src/StickerParty.Api/StickerParty.Api.csproj -c Release -o /app --no-restore /p:UseAppHost=false

# ---- Runtime: one container serves the API, SignalR and the built SPA ----
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=backend /app ./
COPY --from=frontend /src/frontend/dist ./wwwroot/
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_RUNNING_IN_CONTAINER=true
EXPOSE 8080
USER $APP_UID
HEALTHCHECK --interval=30s --timeout=3s --start-period=20s --retries=3 \
  CMD ["dotnet", "StickerParty.Api.dll", "--healthcheck-is-not-supported"]
ENTRYPOINT ["dotnet", "StickerParty.Api.dll"]
