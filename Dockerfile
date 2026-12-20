# Stage 1: build and publish
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY global.json ./
COPY src/SeatHold.Domain/SeatHold.Domain.csproj src/SeatHold.Domain/
COPY src/SeatHold.Application/SeatHold.Application.csproj src/SeatHold.Application/
COPY src/SeatHold.Infrastructure/SeatHold.Infrastructure.csproj src/SeatHold.Infrastructure/
COPY src/SeatHold.Api/SeatHold.Api.csproj src/SeatHold.Api/

RUN dotnet restore src/SeatHold.Api/SeatHold.Api.csproj

COPY src/ src/
RUN dotnet publish src/SeatHold.Api/SeatHold.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

# Stage 2: runtime
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
ENV PORT=8080
EXPOSE 8080

USER app

ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-8080} exec dotnet SeatHold.Api.dll"]
