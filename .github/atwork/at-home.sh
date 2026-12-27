#!/bin/bash
# At home, with internet: the zip for work, and what the company has
set -euo pipefail
T=$(cygpath "$RUNNER_TEMP"); mkdir -p "$T/1-pbar/packages" "$T/artifactory"
git branch -f main HEAD
git bundle create "$T/1-pbar/pbar6.bundle" main --quiet
only_net10() { sed -i 's/8\.0\.100/10.0.100/; s/latestMajor/latestFeature/' "$1/global.json"; }
only_net10 .
export NUGET_PACKAGES; NUGET_PACKAGES=$(cygpath -w "$T/cache-own")
dotnet restore Pbar6.slnx -v q
tr -d '\r' < company/packages.txt | while read -r name version; do [ -n "$name" ] || continue; n=${name,,}; cp "$T/cache-own/$n/$version/$n.$version.nupkg" "$T/1-pbar/packages/"; done
v=$(dotnet --version)
curl -fsSL --retry 3 -o "$T/1-pbar/dotnet-sdk-$v-win-x64.zip" "https://builds.dotnet.microsoft.com/dotnet/Sdk/$v/dotnet-sdk-$v-win-x64.zip"
curl -fsSL --retry 3 -o "$T/net7.zip" https://builds.dotnet.microsoft.com/dotnet/Sdk/7.0.410/dotnet-sdk-7.0.410-win-x64.zip
mkdir -p "$T/net7"; /c/Windows/System32/tar.exe -xf "$(cygpath -w "$T/net7.zip")" -C "$(cygpath -w "$T/net7")"
echo "The zip for work:"; ls -la "$T/1-pbar" "$T/1-pbar/packages"

echo "The company has other versions, and one System package only in a newer one:"
git clone -q . "$T/other"; only_net10 "$T/other"; cat > "$T/other/company/company.props" <<END
<Project><PropertyGroup>
<OracleDriverVersion>23.7.0</OracleDriverVersion><KafkaClientVersion>2.6.1</KafkaClientVersion>
<SerilogVersion>4.2.0</SerilogVersion><SerilogExtensionsVersion>9.0.0</SerilogExtensionsVersion><SerilogConsoleVersion>6.0.0</SerilogConsoleVersion>
</PropertyGroup></Project>
END
NUGET_PACKAGES=$(cygpath -w "$T/cache-other"); (cd "$T/other" && dotnet restore Pbar6.slnx -v q)
find "$T/cache-other" -name '*.nupkg' -exec cp {} "$T/artifactory/" \;
get() { curl -fsSL --retry 3 -o "$T/artifactory/$1.$2.nupkg" "https://api.nuget.org/v3-flatcontainer/$1/$2/$1.$2.nupkg"; }
get oracle.manageddataaccess.core 3.21.150; get librdkafka.redist 2.8.0; get confluent.kafka 1.9.3; get librdkafka.redist 1.9.2; get serilog 3.1.1; get serilog.sinks.console 5.0.1
rm -f "$T"/artifactory/system.configuration.configurationmanager.8.0.0.nupkg; get system.configuration.configurationmanager 8.0.1
ls "$T/artifactory"
npm install -g @anthropic-ai/claude-code > /dev/null 2>&1; claude --version
{ echo "PYTHON=$(command -v python)"; echo "NODE_FOLDER=$(dirname "$(command -v node)")"; echo "NPM_FOLDER=$(cygpath "$(npm prefix -g)")"; } > "$T/tools.sh"
cat "$T/tools.sh"
