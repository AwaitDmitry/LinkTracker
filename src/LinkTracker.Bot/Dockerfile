FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 5205
EXPOSE 5206

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["src/LinkTracker.Bot/LinkTracker.Bot.csproj", "src/LinkTracker.Bot/"]
COPY ["src/LinkTracker.Shared/LinkTracker.Shared.csproj", "src/LinkTracker.Shared/"]
RUN dotnet restore "src/LinkTracker.Bot/LinkTracker.Bot.csproj"
COPY . .
WORKDIR "/src/src/LinkTracker.Bot"
RUN dotnet build "./LinkTracker.Bot.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./LinkTracker.Bot.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "LinkTracker.Bot.dll"]
