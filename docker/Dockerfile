ARG DOTNET_TAG=10.0
FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_TAG} AS build
WORKDIR /src
COPY Emanet.sln ./
COPY src/ ./src/
COPY tests/ ./tests/
RUN dotnet restore Emanet.sln
RUN dotnet publish src/Emanet.Api/Emanet.Api.csproj -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_TAG} AS runtime
WORKDIR /app
COPY --from=build /out ./
ENV ASPNETCORE_URLS=http://+:8080 \
    Emanet__Storage__Path=/data/uploads
VOLUME /data
EXPOSE 8080
ENTRYPOINT ["dotnet", "Emanet.Api.dll"]
