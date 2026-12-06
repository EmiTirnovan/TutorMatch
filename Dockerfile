# Stage 1: Build Angular 21 production bundle
FROM node:22-alpine AS frontend-build
WORKDIR /src/frontend

COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci

COPY frontend/ ./
RUN npm run build

# Stage 2: Restore and publish .NET 11 API
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS backend-build
WORKDIR /src

COPY TutorMatch/src/TutorMatch.Api/TutorMatch.Api.csproj TutorMatch/src/TutorMatch.Api/
RUN dotnet restore TutorMatch/src/TutorMatch.Api/TutorMatch.Api.csproj

COPY TutorMatch/src/TutorMatch.Api/ TutorMatch/src/TutorMatch.Api/
RUN dotnet publish TutorMatch/src/TutorMatch.Api/TutorMatch.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

# Stage 3: Minimal non-root ASP.NET Core 11 runtime serving API + Angular SPA
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production

EXPOSE 8080

COPY --from=backend-build /app/publish ./
COPY --from=frontend-build /src/frontend/dist/frontend/browser ./wwwroot

USER $APP_UID
ENTRYPOINT ["dotnet", "TutorMatch.Api.dll"]
