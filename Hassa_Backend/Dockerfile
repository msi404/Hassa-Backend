FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 5555
EXPOSE 5556

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["Hassa_Backend/Hassa_Backend.csproj", "Hassa_Backend/"]
RUN dotnet restore "Hassa_Backend/Hassa_Backend.csproj"
COPY . .
WORKDIR "/src/Hassa_Backend"
RUN dotnet build "./Hassa_Backend.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./Hassa_Backend.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Hassa_Backend.dll"]
