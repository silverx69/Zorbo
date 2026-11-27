# If you need to use a different base image, please choose the linux/amd64 platform variant and include the fingerprint so that we pin the exact image.
FROM mcr.microsoft.com/dotnet/sdk:11.0@sha256:ebb9071906aedf9f85c1d8eeeba3138a22f31d548ab99658ef3943768bf7321d

ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1 \
    NUGET_PACKAGES=/opt/nuget/packages

# These are support tools that should go into all tasks. Don't alter these unless you need to adjust for a different base image.
RUN apt-get update && apt-get install -y git python3 python3-pip bash curl wget && rm -rf /var/lib/apt/lists/*
RUN ln -sf /usr/bin/python3 /usr/bin/python
RUN mkdir -p /logs
RUN apt-get update && apt-get install -y python3-venv python3-dev && rm -rf /var/lib/apt/lists/*
ENV PIP_BREAK_SYSTEM_PACKAGES=1

# The WORKDIR should always be /app
WORKDIR /app

# --- Task-specific system packages go here, merged into one apt line, e.g.:
RUN apt-get update && apt-get install -y ca-certificates && rm -rf /var/lib/apt/lists/*

# Clone a public repository into /app at an exact commit.
RUN git -c http.version=HTTP/1.1 clone --depth 1 --no-checkout https://github.com/silverx69/Zorbo . \
    && git -c http.version=HTTP/1.1 fetch --depth 1 origin 29ace8e2b8ae5eec64cff5784d13766a0dc2adc4 \
    && git checkout --detach 29ace8e2b8ae5eec64cff5784d13766a0dc2adc4 \
    && rm -rf .git

# Download all required NuGet dependencies
RUN dotnet restore "Zorbo.Core/Zorbo.Core.csproj" -p:NuGetAudit=false
RUN dotnet restore "Zorbo.Chat/Zorbo.Chat.csproj" -p:NuGetAudit=false
RUN dotnet restore "Zorbo.Chat.Client/Zorbo.Chat.Client.csproj" -p:NuGetAudit=false
RUN dotnet restore "Zorbo.Chat.Server/Zorbo.Chat.Server.csproj" -p:NuGetAudit=false
RUN dotnet restore "Zorbo/Zorbo.csproj" -p:NuGetAudit=false

# Configure NuGet for offline restoration
RUN mkdir -p /opt/nuget/feed && find "${NUGET_PACKAGES}" -name '*.nupkg' -exec cp -n {} /opt/nuget/feed/ \;

RUN printf '%s\n' \
    '<?xml version="1.0" encoding="utf-8"?>' \
    '<configuration>' \
    '  <packageSources>' \
    '    <clear />' \
    '    <add key="offline" value="/opt/nuget/feed" />' \
    '  </packageSources>' \
    '</configuration>' \
    > /opt/nuget/NuGet.Offline.Config

# Verify that restoration works using only local packages
RUN --network=none dotnet restore "Zorbo/Zorbo.csproj" \
    --configfile /opt/nuget/NuGet.Offline.Config \
    --force \
    -p:NuGetAudit=false

# Cache xUnit and its dependencies
RUN dotnet new xunit -n OfflineTests -o /tmp/OfflineTests --no-restore \
    && dotnet restore /tmp/OfflineTests/OfflineTests.csproj \
        -p:NuGetAudit=false \
    && rm -rf /tmp/OfflineTests

WORKDIR /app

# Inject the build-artifact .gitignore so those files stay out of the captured
# patch.diff.
### No such file or directory ?
#COPY gitignore /tmp/harbor.gitignore
### No such file or directory ?
#RUN cat /tmp/harbor.gitignore >> .gitignore && rm /tmp/harbor.gitignore

# Checkpoint the starting state as tag v0.1.0-init (test.sh diffs against it).
# Steps are ';'-separated (the commit may no-op) so the tag lands whether or not
# git was already initialized and whether or not the tree has uncommitted changes.
RUN git config --global user.email "eval@bench"; \
    git config --global user.name "Eval Runner"; \
    git init; \
    git add -A; \
    git commit -m "initialize repo" || true; \
    git tag v0.1.0-init

CMD ["bash"]