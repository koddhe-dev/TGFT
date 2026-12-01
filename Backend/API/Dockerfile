# Build context = repo root (Infrastructure embeds /db/migrations at build time).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore against project files first for layer caching.
COPY TGFT.slnx ./
COPY Backend/Core/Domain/Domain.csproj Backend/Core/Domain/
COPY Backend/Core/Application/Application.csproj Backend/Core/Application/
COPY Backend/Infrastructure/Infrastructure.csproj Backend/Infrastructure/
COPY Backend/API/Api.csproj Backend/API/
COPY DiscordBot/Bot.csproj DiscordBot/
RUN dotnet restore Backend/API/Api.csproj

# Copy sources (including db/migrations for the embedded resources) and publish.
COPY Backend/ Backend/
COPY DiscordBot/ DiscordBot/
COPY db/ db/
RUN dotnet publish Backend/API/Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
# fonts-dejavu-core gives ImageSharp a system font for tierlist/board text labels (ADR 0010).
RUN apt-get update \
    && apt-get install -y --no-install-recommends fonts-dejavu-core \
    && rm -rf /var/lib/apt/lists/*
COPY --from=build /app ./
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Api.dll"]
