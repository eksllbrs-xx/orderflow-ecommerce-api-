# Build from the repository root:  docker build -f src/OrderFlow.Api/Dockerfile .
# ---- build stage ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

# Restore first (cached layer) using only project files.
COPY global.json Directory.Build.props ./
COPY src/OrderFlow.Domain/OrderFlow.Domain.csproj src/OrderFlow.Domain/
COPY src/OrderFlow.Api/OrderFlow.Api.csproj src/OrderFlow.Api/
RUN dotnet restore src/OrderFlow.Api/OrderFlow.Api.csproj

COPY .editorconfig ./
COPY src/OrderFlow.Domain/ src/OrderFlow.Domain/
COPY src/OrderFlow.Api/ src/OrderFlow.Api/
RUN dotnet publish src/OrderFlow.Api/OrderFlow.Api.csproj -c Release -o /app --no-restore

# ---- runtime stage ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./

# The official image ships a non-root "app" user; never run as root.
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "OrderFlow.Api.dll"]
