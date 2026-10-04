#See https://aka.ms/containerfastmode to understand how Visual Studio uses this Dockerfile to build your images for faster debugging.

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
# Preserve the legacy HTTP port; .NET 8+ images default to port 8080.
ENV ASPNETCORE_HTTP_PORTS=80
EXPOSE 80
EXPOSE 443

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["SodaL-coursework/SodaL-coursework.csproj", "SodaL-coursework/"]
RUN dotnet restore "SodaL-coursework/SodaL-coursework.csproj"
COPY . .
WORKDIR "/src/SodaL-coursework"
RUN dotnet build "SodaL-coursework.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "SodaL-coursework.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "SodaL-coursework.dll"]
