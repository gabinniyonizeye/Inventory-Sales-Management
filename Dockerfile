FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG GIT_COMMIT_SHA=local-docker
WORKDIR /src

COPY InventorySalesManagement.Api/InventorySalesManagement.Api.csproj InventorySalesManagement.Api/
RUN dotnet restore InventorySalesManagement.Api/InventorySalesManagement.Api.csproj

COPY InventorySalesManagement.Api/ InventorySalesManagement.Api/
RUN dotnet publish InventorySalesManagement.Api/InventorySalesManagement.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    -p:SourceRevisionId=${GIT_COMMIT_SHA}

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
ARG GIT_COMMIT_SHA=local-docker
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    Build__CommitSha=${GIT_COMMIT_SHA} \
    Swagger__Enabled=true

COPY --from=build /app/publish .

EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
  CMD curl -f http://localhost:8080/api/version || exit 1

ENTRYPOINT ["dotnet", "InventorySalesManagement.Api.dll"]
