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
# Receipts (attachments) live in a volume mounted here; the app user must own it.
RUN mkdir -p /data/attachments && chown $APP_UID /data/attachments
USER $APP_UID
ENTRYPOINT ["dotnet", "LeavenOps.Api.dll"]
