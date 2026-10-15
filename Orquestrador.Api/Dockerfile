# Etapa de Build
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["Orquestrador.Api.csproj", "./"]
RUN dotnet restore "./Orquestrador.Api.csproj"
COPY . .
RUN dotnet publish "./Orquestrador.Api.csproj" -c Release -o /app/publish

# Etapa de Execução (Final)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "Orquestrador.Api.dll"]
