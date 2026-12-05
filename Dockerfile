FROM mcr.microsoft.com/dotnet/sdk:10.0.401 AS build
WORKDIR /src
COPY . .

# Jenkins yeh stage alag chalata hai: docker build --target test .
FROM build AS test
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    dotnet test Tests/Tests.csproj -c Release -p:RestoreUseStaticGraphEvaluation=true

FROM build AS publish
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    dotnet publish Api/Api.csproj -c Release -o /out -p:RestoreUseStaticGraphEvaluation=true

FROM mcr.microsoft.com/dotnet/aspnet:10.0.15
WORKDIR /app
COPY --from=publish /out .
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "Api.dll"]
