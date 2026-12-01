# Build context = repo root.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY DiscordBot/Bot.csproj DiscordBot/
RUN dotnet restore DiscordBot/Bot.csproj

COPY DiscordBot/ DiscordBot/
RUN dotnet publish DiscordBot/Bot.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Bot.dll"]
