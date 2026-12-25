FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY bitirme_projesi.csproj .
RUN dotnet restore
COPY . .
RUN dotnet publish -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:5103
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 5103
ENTRYPOINT ["dotnet", "bitirme_projesi.dll"]
