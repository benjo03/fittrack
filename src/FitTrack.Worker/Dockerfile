FROM mcr.microsoft.com/dotnet/sdk:10.0.405-alpine3.24 AS build
WORKDIR /src
COPY src/FitTrack.Contracts/FitTrack.Contracts.csproj src/FitTrack.Contracts/
COPY src/FitTrack.Worker/FitTrack.Worker.csproj src/FitTrack.Worker/
RUN dotnet restore src/FitTrack.Worker/FitTrack.Worker.csproj
COPY src/FitTrack.Contracts/ src/FitTrack.Contracts/
COPY src/FitTrack.Worker/ src/FitTrack.Worker/
RUN dotnet publish src/FitTrack.Worker/FitTrack.Worker.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0.16-alpine3.24 AS final
WORKDIR /app
COPY --from=build --chown=app:app /app/publish .
USER app
ENTRYPOINT ["dotnet", "FitTrack.Worker.dll"]
