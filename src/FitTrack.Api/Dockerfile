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
# Pre-create the uploads folder owned by the non-root user so a fresh named volume inherits that ownership.
RUN mkdir -p /app/uploads && chown app:app /app/uploads
COPY --from=build --chown=app:app /app/publish .
USER app
ENTRYPOINT ["dotnet", "FitTrack.Api.dll"]
