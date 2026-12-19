FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/LeavenOps.Api/LeavenOps.Api.csproj src/LeavenOps.Api/
RUN dotnet restore src/LeavenOps.Api/LeavenOps.Api.csproj
COPY src/ src/
RUN dotnet publish src/LeavenOps.Api/LeavenOps.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
# Receipts (attachments) and the keys that sign the login cookie live in volumes mounted here;
# the app user must own both so a fresh volume starts writable.
RUN mkdir -p /data/attachments /home/app/.aspnet/DataProtection-Keys \
    && chown $APP_UID /data/attachments \
    && chown -R $APP_UID /home/app/.aspnet
USER $APP_UID
ENTRYPOINT ["dotnet", "LeavenOps.Api.dll"]
