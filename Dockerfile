# syntax=docker/dockerfile:1

# Build for the server, from any computer:
#   docker buildx build --platform linux/amd64 --load -t daily-api .

# --- Build -------------------------------------------------------------------
# Runs on the computer's own processor. The compiled files work on any processor.
# Use the same SDK version as global.json.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0.101 AS build
WORKDIR /source

# Only the files that list packages, so Docker reuses this step until they change.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/DailyApi/DailyApi.csproj src/DailyApi/
RUN dotnet restore src/DailyApi/DailyApi.csproj

COPY .editorconfig ./
COPY src/ src/
RUN dotnet publish src/DailyApi/DailyApi.csproj --no-restore -c Release -o /app -p:UseAppHost=false

# --- Run ---------------------------------------------------------------------
# No SDK or source code here. "11.0" gets security updates each time the image is rebuilt.
FROM mcr.microsoft.com/dotnet/aspnet:11.0-alpine
WORKDIR /app
COPY --from=build /app ./

# HTTP only: Coolify's proxy handles HTTPS. A port above 1024 needs no root rights.
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

# The non-root user that comes with the .NET image.
USER $APP_UID

# wget comes with Alpine. Coolify's own check can use it too.
HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \
    CMD wget -q -O /dev/null http://127.0.0.1:8080/health || exit 1

ENTRYPOINT ["dotnet", "DailyApi.dll"]
