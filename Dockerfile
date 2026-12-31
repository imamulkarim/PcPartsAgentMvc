FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/PcPartsAgentMvc.Web/PcPartsAgentMvc.Web.csproj", "src/PcPartsAgentMvc.Web/"]
RUN dotnet restore "src/PcPartsAgentMvc.Web/PcPartsAgentMvc.Web.csproj"

COPY . .
RUN dotnet publish "src/PcPartsAgentMvc.Web/PcPartsAgentMvc.Web.csproj" \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

RUN apt-get update \
    && apt-get install --yes --no-install-recommends curl ca-certificates \
    && rm -rf /var/lib/apt/lists/*

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build --chown=1654:1654 /app/publish/ ./
COPY --from=build --chown=1654:1654 /src/src/PcPartsAgentMvc.Web/wwwroot/docs/ ./wwwroot/docs/
COPY --from=build --chown=1654:1654 /src/src/PcPartsAgentMvc.Web/Storage/maf-skills/ ./Storage/maf-skills/

RUN test -f /app/wwwroot/docs/terms-and-conditions.pdf \
    && test -f /app/Storage/maf-skills/scope-guard/SKILL.md \
    && test -f /app/Storage/maf-skills/policy-rag/SKILL.md

USER 1654
ENTRYPOINT ["dotnet", "PcPartsAgentMvc.Web.dll"]
