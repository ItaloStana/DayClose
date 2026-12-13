# Render entrypoint (dockerContext = repo root)
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY NuGet.Config ./
COPY src/DayClose.Api/DayClose.Api.csproj src/DayClose.Api/
RUN dotnet restore src/DayClose.Api/DayClose.Api.csproj
COPY src/DayClose.Api/ src/DayClose.Api/
RUN dotnet publish src/DayClose.Api/DayClose.Api.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:10000
EXPOSE 10000
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "DayClose.Api.dll"]