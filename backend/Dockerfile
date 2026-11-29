FROM mcr.microsoft.com/dotnet/sdk:11.0 AS source
WORKDIR /src
COPY global.json ./
COPY backend/Directory.Build.props backend/Directory.Packages.props backend/TapNi.slnx ./backend/
COPY backend/src/TapNi.Api/TapNi.Api.csproj ./backend/src/TapNi.Api/
COPY backend/tests/TapNi.Api.Tests/TapNi.Api.Tests.csproj ./backend/tests/TapNi.Api.Tests/

FROM source AS publish
RUN dotnet restore backend/src/TapNi.Api
COPY backend/src/TapNi.Api/ ./backend/src/TapNi.Api/
RUN dotnet publish backend/src/TapNi.Api -c Release --no-restore -o /out

FROM source AS tests
RUN dotnet restore backend/TapNi.slnx
COPY backend/ ./backend/
COPY catalog/ ./catalog/
COPY contracts/ ./contracts/
COPY samples/ ./samples/
ENV TAPNI_TEST_CATALOG=/src/catalog
CMD ["dotnet", "test", "--solution", "backend/TapNi.slnx", "--no-restore"]

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS api
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=publish /out/ ./
COPY catalog/ ./catalog/
COPY samples/ ./samples/
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "TapNi.Api.dll"]
