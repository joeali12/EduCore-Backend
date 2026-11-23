FROM mcr.microsoft.com/dotnet/sdk:10.0.403 AS build
WORKDIR /src
COPY . .
RUN find . -type d \( -name 'bin\\Debug' -o -name 'bin\\Release' -o -name 'obj\\Debug' -o -name 'obj\\Release' \) -prune -exec rm -rf -- '{}' +
RUN dotnet restore EduCore.slnx
RUN dotnet publish src/EduCore.Api/EduCore.Api.csproj -c Release -o /out --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_EnableDiagnostics=0
EXPOSE 8080
COPY --from=build /out .
USER app
ENTRYPOINT ["dotnet", "EduCore.Api.dll"]
