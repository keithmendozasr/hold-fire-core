# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/HoldFire.Api/HoldFire.Api.csproj src/HoldFire.Api/
RUN dotnet restore src/HoldFire.Api/HoldFire.Api.csproj
COPY src/ src/
RUN dotnet publish src/HoldFire.Api/HoldFire.Api.csproj --configuration Release --no-restore --output /app

# chiseled-extra: minimal and non-root, with the time zone data and ICU that America/New_York needs (ADR 0002).
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra
WORKDIR /app
COPY --from=build /app .
EXPOSE 8080
ENTRYPOINT ["dotnet", "HoldFire.Api.dll"]
