# ---- build stage ----
FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:ea8bde36c11b6e7eec2656d0e59101d4462f6bd630730f2c8201ed0572b295d5 AS build
WORKDIR /src
COPY AegisVault.sln .
COPY AegisVault.Api/AegisVault.Api.csproj AegisVault.Api/
COPY AegisVault.Tests/AegisVault.Tests.csproj AegisVault.Tests/
# NuGet's api.nuget.org service-index fetch occasionally returns a transient non-JSON error page
# (NU1301: "content is not a valid JSON object"), failing an otherwise-fine build. Retry with backoff.
RUN n=1; until dotnet restore AegisVault.Api/AegisVault.Api.csproj; do \
        if [ "$n" -ge 5 ]; then echo "dotnet restore failed after $n attempts" >&2; exit 1; fi; \
        echo "restore attempt $n failed; retrying in $((n * 5))s..."; sleep "$((n * 5))"; n=$((n + 1)); \
    done
COPY . .
# --no-restore: packages are already restored above (and .dockerignore keeps host obj/ from clobbering
# them), so publish reuses that and never touches the network a second time.
RUN dotnet publish AegisVault.Api/AegisVault.Api.csproj -c Release -o /app /p:UseAppHost=false --no-restore

# ---- runtime stage ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:7644f992230d35cf230017189d4038c0ae0f7388b13f4f7ae1900a155bafb597 AS runtime
WORKDIR /app
COPY --from=build /app .
RUN apt-get update \
    && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*
# Pre-create the Data Protection keys directory with app-user ownership so the named
# volume mounted there inherits the right permissions on first mount.
RUN mkdir -p /var/aegis/dp-keys && chown -R $APP_UID:$APP_UID /var/aegis
ENV ASPNETCORE_HTTP_PORTS=5000
EXPOSE 5000
# Run as the built-in non-root user (security baseline)
USER $APP_UID
ENTRYPOINT ["dotnet", "AegisVault.Api.dll"]
