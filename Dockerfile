# Build a framework-dependent assembly in the SDK image.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY global.json ./
COPY UserApi/UserApi.csproj UserApi/packages.lock.json UserApi/NuGet.config UserApi/
RUN dotnet restore UserApi/UserApi.csproj --locked-mode

COPY UserApi/ UserApi/
RUN dotnet publish UserApi/UserApi.csproj --configuration Release --no-restore \
    --output /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish/ ./

# Make the application files readable by the non-root ASP.NET user
RUN chmod -R a+rX /app

ENV ASPNETCORE_URLS=http://+:5224
EXPOSE 5224

USER $APP_UID

ENTRYPOINT ["dotnet", "UserApi.dll"]