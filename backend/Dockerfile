FROM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build
WORKDIR /src
COPY ServiceDesk.Api/ServiceDesk.Api.csproj ServiceDesk.Api/
COPY ServiceDesk.Application/ServiceDesk.Application.csproj ServiceDesk.Application/
COPY ServiceDesk.Domain/ServiceDesk.Domain.csproj ServiceDesk.Domain/
COPY ServiceDesk.Infrastructure/ServiceDesk.Infrastructure.csproj ServiceDesk.Infrastructure/
RUN dotnet restore ServiceDesk.Api/ServiceDesk.Api.csproj
COPY . ./
RUN dotnet publish ServiceDesk.Api/ServiceDesk.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-noble-chiseled-extra AS final
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "ServiceDesk.Api.dll"]
