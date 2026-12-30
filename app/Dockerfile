ARG BASE_VERSION=11.0
FROM node:26-bookworm-slim AS assets
WORKDIR /build
COPY app/package.json app/package-lock.json ./
RUN npm ci
COPY app/Frontend Frontend
COPY app/wwwroot wwwroot
RUN npm run build

FROM mcr.microsoft.com/dotnet/aspnet:${BASE_VERSION}-alpine AS base
LABEL author="Riccardo Ciucci <riccardo@ciucci.dev>" description="Amichiamoci web app"

RUN apk add --no-cache \
        openssl ca-certificates \
        curl wget \
        icu-libs icu-data-full tzdata \
 && rm -rf /var/cache/apk/* 

ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false
ENV LC_ALL=it_IT.UTF-8
ENV LANG=it_IT.UTF-8
# The app reads dates and times from the container clock.
ENV TZ=Europe/Rome

# Include the VS Code's debugger to troubleshoot
ARG BUILD_CONFIGURATION=Release
RUN if [ "$BUILD_CONFIGURATION" = "Debug" ]; then \
      curl -sSL https://aka.ms/getvsdbgsh | sh /dev/stdin -v latest -l /vsdbg; \
    fi

FROM mcr.microsoft.com/dotnet/sdk:${BASE_VERSION} AS build
WORKDIR /build
COPY app/Amichiamoci.App.csproj app/packages.lock.json ./
RUN dotnet restore --locked-mode
COPY app/ .
COPY dev/licenses.cs /tools/licenses.cs
RUN dotnet run --file /tools/licenses.cs
COPY --from=assets /build/wwwroot ./wwwroot
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish --no-restore -c "$BUILD_CONFIGURATION" -o /publish --no-self-contained

FROM base
WORKDIR /amichiamoci
COPY --from=build /publish .
# Docker lets unprivileged users open port 80.
RUN adduser -D amichiamoci \
 && install -d -m 0700 -o amichiamoci -g amichiamoci logs
# Rotating log of the received requests.
VOLUME ["/amichiamoci/logs"]
USER amichiamoci

EXPOSE 80
ENV ASPNETCORE_HTTP_PORTS=80

HEALTHCHECK --interval=10s --timeout=3s --retries=5 CMD curl -fsS http://127.0.0.1/health/live || exit 1
ENTRYPOINT ["dotnet", "Amichiamoci.App.dll"]
