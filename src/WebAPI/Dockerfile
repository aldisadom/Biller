# The API image. Built by docker-compose.yml (the local stack, Biller's CI and BillioIntegrationTest's CI)
# and by the _test-stack skill. Build context: the repo root (docker build -f src/WebAPI/Dockerfile .).
# BILLER_LOCAL_CONTRACTS=true builds against a BillerContracts checkout given as the build context
# "contracts" (docker-compose.local-contracts.yml, make run-local) instead of the NuGet package.

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER app
WORKDIR /app
EXPOSE 8070
EXPOSE 8071

# Empty unless the build context "contracts" replaces it
FROM scratch AS contracts

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
ARG BILLER_LOCAL_CONTRACTS=false
WORKDIR /src
COPY --from=contracts / /BillerContracts/
RUN rm -rf /BillerContracts/*/bin /BillerContracts/*/obj
COPY ["src/WebAPI/WebAPI.csproj", "src/WebAPI/"]
COPY ["src/Infrastructure/Infrastructure.csproj", "src/Infrastructure/"]
COPY ["src/Application/Application.csproj", "src/Application/"]
COPY ["src/Domain/Domain.csproj", "src/Domain/"]
COPY ["src/Validators/Validators.csproj", "src/Validators/"]
RUN dotnet restore "./src/WebAPI/./WebAPI.csproj" -p:BillerLocalContracts=$BILLER_LOCAL_CONTRACTS
COPY . .
WORKDIR "/src/src/WebAPI"
RUN dotnet build "./WebAPI.csproj" -c $BUILD_CONFIGURATION -o /app/build -p:BillerLocalContracts=$BILLER_LOCAL_CONTRACTS

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
ARG BILLER_LOCAL_CONTRACTS=false
RUN dotnet publish "./WebAPI.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false -p:BillerLocalContracts=$BILLER_LOCAL_CONTRACTS

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "WebAPI.dll"]