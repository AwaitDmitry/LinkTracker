FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["src/LinkTracker.Scrapper.Infrastructure.Dapper/LinkTracker.Scrapper.Infrastructure.Dapper.csproj", "src/LinkTracker.Scrapper.Infrastructure.Dapper/"]
COPY ["src/LinkTracker.Scrapper.Infrastructure.EF/LinkTracker.Scrapper.Infrastructure.EF.csproj", "src/LinkTracker.Scrapper.Infrastructure.EF/"]
COPY ["src/LinkTracker.Scrapper.Infrastructure.Migrations/LinkTracker.Scrapper.Infrastructure.Migrations.csproj", "src/LinkTracker.Scrapper.Infrastructure.Migrations/"]
COPY ["src/LinkTracker.Scrapper.Application/LinkTracker.Scrapper.Application.csproj", "src/LinkTracker.Scrapper.Application/"]
COPY ["src/LinkTracker.Scrapper.Infrastructure.ExternalSources/LinkTracker.Scrapper.Infrastructure.ExternalSources.csproj", "src/LinkTracker.Scrapper.Infrastructure.ExternalSources/"]
COPY ["src/LinkTracker.Scrapper.Infrastructure.Delivery.Bot/LinkTracker.Scrapper.Infrastructure.Delivery.Bot.csproj", "src/LinkTracker.Scrapper.Infrastructure.Delivery.Bot/"]
COPY ["src/LinkTracker.Scrapper.Domain/LinkTracker.Scrapper.Domain.csproj", "src/LinkTracker.Scrapper.Domain/"]
COPY ["src/LinkTracker.Scrapper.Infrastructure.Messaging.Kafka/LinkTracker.Scrapper.Infrastructure.Messaging.Kafka.csproj", "src/LinkTracker.Scrapper.Infrastructure.Messaging.Kafka/"]
COPY ["src/LinkTracker.Scrapper/LinkTracker.Scrapper.csproj", "src/LinkTracker.Scrapper/"]
COPY ["src/LinkTracker.Shared/LinkTracker.Shared.csproj", "src/LinkTracker.Shared/"]
RUN dotnet restore "src/LinkTracker.Scrapper/LinkTracker.Scrapper.csproj"
COPY . .
WORKDIR "/src/src/LinkTracker.Scrapper"
RUN dotnet build "./LinkTracker.Scrapper.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./LinkTracker.Scrapper.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "LinkTracker.Scrapper.dll"]
