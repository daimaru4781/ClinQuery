FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ClinQuery.Api/ClinQuery.Api.csproj ClinQuery.Api/
RUN dotnet restore ClinQuery.Api/ClinQuery.Api.csproj
COPY ClinQuery.Api/ ClinQuery.Api/
RUN dotnet publish ClinQuery.Api/ClinQuery.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
# .NET 8 以降のイメージは 8080 番で待ち受け、root 以外のユーザー（app）で動く
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "ClinQuery.Api.dll"]
