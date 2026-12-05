FROM mcr.microsoft.com/dotnet/sdk:10.0.401 AS build
WORKDIR /src
COPY . .
RUN dotnet publish Api/Api.csproj -c Release -o /out -p:RestoreUseStaticGraphEvaluation=true

FROM mcr.microsoft.com/dotnet/aspnet:10.0.15
WORKDIR /app
COPY --from=build /out .
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "Api.dll"]
