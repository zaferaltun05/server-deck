FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/ServerDeck.Server/ServerDeck.Server.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
RUN adduser --disabled-password --gecos "" serverdeck && mkdir -p /app/data && chown -R serverdeck:serverdeck /app
COPY --from=build /app/publish .
USER serverdeck
# Bind 0.0.0.0 inside container namespace; publish strictly to host loopback:
#   docker run -p 127.0.0.1:8080:8080 -v serverdeck-data:/app/data server-deck
ENV SERVERDECK_BIND=http://0.0.0.0:8080
ENV SERVERDECK_DATA_DIR=/app/data
EXPOSE 8080
ENTRYPOINT ["dotnet", "server-deck.dll"]
