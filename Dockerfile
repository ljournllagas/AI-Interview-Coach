# Multi-stage build for the API image run on Google Cloud Run.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props ./
COPY content/ content/
COPY src/ src/

RUN dotnet publish src/InterviewCoach.Api/InterviewCoach.Api.csproj \
    --configuration Release \
    --output /app

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS runtime
WORKDIR /app
RUN apt-get update \
    && apt-get install -y --no-install-recommends python3 \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app ./

USER app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "InterviewCoach.Api.dll"]
