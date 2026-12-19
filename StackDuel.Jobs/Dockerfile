FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
RUN apt-get update \
    && apt-get install -y --no-install-recommends \
    clang zlib1g-dev
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["Directory.Packages.props","."]
COPY ["Directory.Build.props","."]
COPY ["StackDuel.Kernel/StackDuel.Kernel.csproj","StackDuel.Kernel/"]
COPY ["StackDuel.Jobs/StackDuel.Jobs.csproj","StackDuel.Jobs/"]
RUN dotnet restore "./StackDuel.Jobs/StackDuel.Jobs.csproj"
COPY . .
WORKDIR "/src/StackDuel.Jobs"

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./StackDuel.Jobs.csproj" -c $BUILD_CONFIGURATION -o /app/publish
RUN rm -f /app/publish/*.dbg

FROM mcr.microsoft.com/dotnet/runtime-deps:11.0-resolute-chiseled AS final
WORKDIR /app
ENV NO_COLOR=1
COPY --from=publish /app/publish .
ENTRYPOINT ["./StackDuel.Jobs"]
