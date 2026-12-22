FROM mcr.microsoft.com/dotnet/sdk:10.0.405-alpine3.24 AS build
WORKDIR /src
COPY src/FitTrack.Contracts/FitTrack.Contracts.csproj src/FitTrack.Contracts/
COPY src/FitTrack.Api/FitTrack.Api.csproj src/FitTrack.Api/
RUN dotnet restore src/FitTrack.Api/FitTrack.Api.csproj
COPY src/FitTrack.Contracts/ src/FitTrack.Contracts/
COPY src/FitTrack.Api/ src/FitTrack.Api/
RUN dotnet publish src/FitTrack.Api/FitTrack.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-alpine3.24 AS final
WORKDIR /app
# Microsoft.Data.SqlClient does not run in the globalization-invariant mode that Alpine images enable by default.
RUN apk add --no-cache icu-libs icu-data-full
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false
# Pre-create the uploads and models folders owned by the non-root user so fresh named volumes inherit that ownership.
RUN mkdir -p /app/uploads /app/models && chown app:app /app/uploads /app/models
COPY --from=build --chown=app:app /app/publish .
USER app
ENTRYPOINT ["dotnet", "FitTrack.Api.dll"]
