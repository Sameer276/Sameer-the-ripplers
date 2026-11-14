FROM mcr.microsoft.com/dotnet/sdk:10.0.403@sha256:212fe4cb74627d5adf9817a4088906ae3edff1bd853bb27565d4b46731efe61e AS build
WORKDIR /source
COPY Directory.Build.props NuGet.Config global.json ./
COPY services/api/ services/api/
RUN dotnet restore services/api/TheRipplers.Api.csproj --locked-mode -r linux-x64 -p:SelfContained=false
RUN dotnet publish services/api/TheRipplers.Api.csproj -c Release -r linux-x64 --self-contained false -o /app --no-restore /p:UseAppHost=false
RUN mkdir -p /keys && touch /keys/.keep && chmod 0700 /keys

FROM mcr.microsoft.com/dotnet/aspnet:10.0.14-noble-chiseled-extra@sha256:a9298ccc39c6258ae71228479e2f3f8d2ceb6639a9927262a4b0ff7d319a0e7e
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
ENV DataProtection__KeysPath=/var/lib/ripplers/keys
COPY --from=build --chown=1654:1654 /keys /var/lib/ripplers/keys
EXPOSE 8080
USER $APP_UID
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s CMD ["dotnet", "TheRipplers.Api.dll", "--health-probe"]
ENTRYPOINT ["dotnet", "TheRipplers.Api.dll"]
