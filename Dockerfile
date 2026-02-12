# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY src/WhatsAppBot.Api/WhatsAppBot.Api.csproj ./WhatsAppBot.Api/
RUN dotnet restore WhatsAppBot.Api/WhatsAppBot.Api.csproj

COPY src/WhatsAppBot.Api/ ./WhatsAppBot.Api/
RUN dotnet publish WhatsAppBot.Api/WhatsAppBot.Api.csproj -c Release -o /app/publish

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .

# Railway, Render, etc. use PORT env variable
ENV ASPNETCORE_URLS=http://+:${PORT:-8080}
ENV ASPNETCORE_ENVIRONMENT=Production

EXPOSE 8080

ENTRYPOINT ["dotnet", "WhatsAppBot.Api.dll"]
