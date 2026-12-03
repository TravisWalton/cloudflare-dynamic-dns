FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/CloudflareDynamicDns/CloudflareDynamicDns.csproj CloudflareDynamicDns/
RUN dotnet restore CloudflareDynamicDns/CloudflareDynamicDns.csproj
COPY src/CloudflareDynamicDns/ CloudflareDynamicDns/
RUN dotnet publish CloudflareDynamicDns/CloudflareDynamicDns.csproj -c Release -o /app --no-restore /p:UseAppHost=false

# Chiseled: no shell or package manager, runs as a non-root user by default.
FROM mcr.microsoft.com/dotnet/runtime:10.0-noble-chiseled
WORKDIR /app
COPY --from=build /app .
ENV CHECK_INTERVAL=5m
ENTRYPOINT ["dotnet", "CloudflareDynamicDns.dll"]
