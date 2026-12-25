
# Test stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS test

WORKDIR /src

# Copy SDK configuration
COPY global.json ./

# Copy UserApi project dependencies
COPY UserApi/UserApi.csproj UserApi/
COPY UserApi/packages.lock.json UserApi/
COPY UserApi/NuGet.config UserApi/

# Copy test project
COPY UserApi.Tests/UserApi.Tests.csproj UserApi.Tests/

# Restore dependencies
RUN dotnet restore UserApi.Tests/UserApi.Tests.csproj

# Copy source code
COPY UserApi/ UserApi/
COPY UserApi.Tests/ UserApi.Tests/

# Run tests
# WORKDIR /src/UserApi.Tests

# RUN dotnet test UserApi.Tests.csproj \
#     --configuration Release \
#     --no-restore
