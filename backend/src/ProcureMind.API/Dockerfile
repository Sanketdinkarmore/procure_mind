FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ProcureMind.sln ./
COPY src/ProcureMind.API/ProcureMind.API.csproj src/ProcureMind.API/
COPY src/ProcureMind.Application/ProcureMind.Application.csproj src/ProcureMind.Application/
COPY src/ProcureMind.Domain/ProcureMind.Domain.csproj src/ProcureMind.Domain/
COPY src/ProcureMind.Infrastructure/ProcureMind.Infrastructure.csproj src/ProcureMind.Infrastructure/

RUN dotnet restore src/ProcureMind.API/ProcureMind.API.csproj

COPY src/ src/

RUN dotnet publish src/ProcureMind.API/ProcureMind.API.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish .

# The storage folder holds uploaded documents; it must survive container rebuilds
# (mount a volume) and be owned by the non-root runtime user.
RUN mkdir -p /app/storage && chown -R app:app /app

USER app

ENTRYPOINT ["dotnet", "ProcureMind.API.dll"]
