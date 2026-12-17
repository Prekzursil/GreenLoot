# See https://aka.ms/customizecontainer to learn how to customize your debug container and how Visual Studio uses this Dockerfile to build your images for faster debugging.

# This stage is used when running from VS in fast mode (Default for Debug configuration)
# Production notes: the app runs as the non-root user $APP_UID of the base image and listens on
# plain HTTP only (ASPNETCORE_HTTP_PORTS, 8080 by default); TLS is terminated by the reverse proxy
# in front of it, so no HTTPS port or certificate is needed. Port 8081 is used only by the Visual
# Studio container tools, for the development certificate. Liveness: GET /api/health
# (?complet=true also checks the database).
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081


# This stage is used to build the service project
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["GreenLoot.Api/GreenLoot.Api.csproj","GreenLoot.Api/"]
COPY ["GreenLoot.Application/GreenLoot.Application.csproj","GreenLoot.Application/"]
COPY ["GreenLoot.Domain/GreenLoot.Domain.csproj","GreenLoot.Domain/"]
COPY ["GreenLoot.Infrastructure/GreenLoot.Infrastructure.csproj","GreenLoot.Infrastructure/"]
RUN dotnet restore "./GreenLoot.Api/GreenLoot.Api.csproj"
COPY . .
WORKDIR "/src/GreenLoot.Api"
RUN dotnet build "./GreenLoot.Api.csproj" -c $BUILD_CONFIGURATION -o /app/build

# This stage is used to publish the service project to be copied to the final stage
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./GreenLoot.Api.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

# This stage is used in production or when running from VS in regular mode (Default when not using the Debug configuration)
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "GreenLoot.Api.dll"]