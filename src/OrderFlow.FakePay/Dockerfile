# Build from the repository root:  docker build -f src/OrderFlow.FakePay/Dockerfile .
# ---- build stage ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

COPY global.json Directory.Build.props ./
COPY src/OrderFlow.FakePay/OrderFlow.FakePay.csproj src/OrderFlow.FakePay/
RUN dotnet restore src/OrderFlow.FakePay/OrderFlow.FakePay.csproj

COPY .editorconfig ./
COPY src/OrderFlow.FakePay/ src/OrderFlow.FakePay/
RUN dotnet publish src/OrderFlow.FakePay/OrderFlow.FakePay.csproj -c Release -o /app --no-restore

# ---- runtime stage ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./

USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "OrderFlow.FakePay.dll"]
