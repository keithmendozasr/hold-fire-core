# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json dotnet-tools.json Directory.Build.props Directory.Packages.props ./
RUN dotnet tool restore
COPY src/HoldFire.Api/HoldFire.Api.csproj src/HoldFire.Api/
RUN dotnet restore src/HoldFire.Api/HoldFire.Api.csproj
COPY src/HoldFire.Sweep/HoldFire.Sweep.csproj src/HoldFire.Sweep/
RUN dotnet restore src/HoldFire.Sweep/HoldFire.Sweep.csproj
COPY src/ src/
RUN dotnet publish src/HoldFire.Api/HoldFire.Api.csproj --configuration Release --no-restore --output /app

# EF Core migration bundle, run as its own step before a new version takes traffic (ADR 0001).
FROM build AS bundle
RUN dotnet ef migrations bundle --project src/HoldFire.Api --configuration Release --self-contained --target-runtime linux-x64 --output /bundle/efbundle

FROM mcr.microsoft.com/dotnet/runtime-deps:10.0-noble-chiseled-extra AS migrate
WORKDIR /bundle
COPY --from=bundle /bundle/efbundle .
ENTRYPOINT ["./efbundle"]

# Sweep job for idle attempts (PRD 0004 6.1) and interrupted grading (PRD 0005 10.4). The host runs it about every minute (ADR 0004).
FROM build AS sweep-build
RUN dotnet publish src/HoldFire.Sweep/HoldFire.Sweep.csproj --configuration Release --no-restore --output /sweep

FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra AS sweep
WORKDIR /sweep
COPY --from=sweep-build /sweep .
ENTRYPOINT ["dotnet", "HoldFire.Sweep.dll"]

# chiseled-extra: minimal and non-root, with the time zone data and ICU that America/New_York needs (ADR 0002).
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra AS api
WORKDIR /app
COPY --from=build /app .
EXPOSE 8080
ENTRYPOINT ["dotnet", "HoldFire.Api.dll"]
