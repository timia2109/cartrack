FROM oven/bun:1.4.4 AS frontend-build
WORKDIR /workspace/src/CarTrack.Web
COPY src/CarTrack.Web/package.json src/CarTrack.Web/bun.lock ./
RUN bun install --frozen-lockfile
COPY src/CarTrack.Web/ ./
RUN bun run typecheck && bun test && bun run build

FROM mcr.microsoft.com/dotnet/sdk:10.0.405-noble AS backend-build
WORKDIR /workspace
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/ ./src/
RUN dotnet restore src/CarTrack.Api/CarTrack.Api.csproj --locked-mode
COPY --from=frontend-build /workspace/src/CarTrack.Api/wwwroot ./src/CarTrack.Api/wwwroot
ARG CARTRACK_BUILD_VERSION
ARG CARTRACK_BUILD_COMMIT
RUN dotnet publish src/CarTrack.Api/CarTrack.Api.csproj --no-restore \
    --configuration Release --output /app/publish -p:UseAppHost=false \
    -p:CarTrackBuildVersion="$CARTRACK_BUILD_VERSION" -p:SourceRevisionId="$CARTRACK_BUILD_COMMIT"

RUN bash src/CarTrack.Api/collect-nuget-notices.sh /root/.nuget/packages /app/nuget-notices

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-noble AS runtime
RUN apt-get update && apt-get install -y --no-install-recommends libvips-tools libheif-plugin-libde265 \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=backend-build /app/publish/ ./
COPY LICENSE THIRD-PARTY-NOTICES.md ./
COPY licenses/ ./licenses/
COPY --from=backend-build /app/nuget-notices/ ./licenses/nuget/
RUN dpkg-query -W -f='${binary:Package}\t${Version}\t${source:Package}\t${source:Version}\n' > /app/licenses/ubuntu-packages.tsv
USER $APP_UID
HEALTHCHECK --interval=10s --timeout=5s --start-period=90s --retries=3 \
    CMD ["dotnet", "CarTrack.Api.dll", "--health-check"]
ENTRYPOINT ["dotnet", "CarTrack.Api.dll"]
