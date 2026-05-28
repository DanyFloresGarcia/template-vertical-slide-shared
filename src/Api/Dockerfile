FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["src/Api/Api.csproj", "src/Api/"]
COPY ["src/Modules/WebSol/WebSol.csproj", "src/Modules/WebSol/"]
COPY ["src/Modules/CRMAtlanticCloud/CRMAtlanticCloud.csproj", "src/Modules/CRMAtlanticCloud/"]
COPY ["src/Shared/Shared.Abstractions/Shared.Abstractions.csproj", "src/Shared/Shared.Abstractions/"]
COPY ["src/Shared/Shared.Common/Shared.Common.csproj", "src/Shared/Shared.Common/"]
COPY ["src/Shared/Shared.Providers.Secrets/Shared.Providers.Secrets.csproj", "src/Shared/Shared.Providers.Secrets/"]
COPY ["src/Shared/Shared.Providers.Sql/Shared.Providers.Sql.csproj", "src/Shared/Shared.Providers.Sql/"]
COPY ["src/Shared/Shared.Providers.Firestore/Shared.Providers.Firestore.csproj", "src/Shared/Shared.Providers.Firestore/"]
COPY ["src/Shared/Shared.Providers.Crypto/Shared.Providers.Crypto.csproj", "src/Shared/Shared.Providers.Crypto/"]
RUN dotnet restore "src/Api/Api.csproj"
COPY . .
WORKDIR "/src/src/Api"
RUN dotnet publish "Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

RUN groupadd --system appgroup && useradd --system --gid appgroup --no-create-home appuser
USER appuser

COPY --from=build /app/publish .

EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production

ENTRYPOINT ["dotnet", "Api.dll"]
