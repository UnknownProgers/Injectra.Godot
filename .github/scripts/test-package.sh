#!/usr/bin/env bash
set -euo pipefail

# Rebuild the demo outside the repository, using only the two release artifacts.
work=$(mktemp -d "$RUNNER_TEMP/injectra.XXXXXXXX")
game="$work/game"
mkdir "$game" "$work/feed"
cp global.json Core/project.godot Core/main.tscn "$game/"
cp -r Core/Demo "$game/"
unzip -q "release/Injectra.Godot-$PACKAGE_VERSION.zip" -d "$game"
generator="Injectra.Godot.Generation"
cp "release/$generator.$PACKAGE_VERSION.nupkg" "$work/feed/"
export NUGET_PACKAGES="$work/packages"
cd "$game"
# The consumer project and its NuGet dependency must have distinct names.
sed -i 's/^project\/assembly_name=.*/project\/assembly_name="SmokeGame"/' project.godot
cat > NuGet.Config <<'XML'
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="../feed" />
    <add key="nuget" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="Injectra.Godot.Generation" /></packageSource>
    <packageSource key="nuget"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
XML
# Use the installation snippet shipped to users.
{
    echo "<Project Sdk=\"Godot.NET.Sdk/$GODOT_VERSION\">"
    echo '<PropertyGroup><TargetFramework>net10.0</TargetFramework><Nullable>enable</Nullable><EnableDynamicLoading>true</EnableDynamicLoading></PropertyGroup>'
    sed -n '/^<ItemGroup>$/,/^<\/ItemGroup>$/p' addons/injectra/README.md
    echo '</Project>'
} > SmokeGame.csproj
grep -Fq "Include=\"$generator\" Version=\"$PACKAGE_VERSION\"" SmokeGame.csproj
dotnet new sln --format sln -n SmokeGame
dotnet sln SmokeGame.sln add SmokeGame.csproj
dotnet build SmokeGame.csproj -p:EmitCompilerGeneratedFiles=true
find .godot -name '*DemoActor.Injectra.g.cs' -print | grep 'Injectra.g.cs$'
timeout 60 "$GODOT_BIN" --headless --editor --import

run_demo() {
    timeout 60 "$1" --headless --quit-after 60 2>&1 | tee "$RUNNER_TEMP/demo.log"
    grep -q '^PASS: demo scope' "$RUNNER_TEMP/demo.log"
    if grep -Eq '^(ERROR:|SCRIPT ERROR:)' "$RUNNER_TEMP/demo.log"; then exit 1; fi
}

run_demo "$GODOT_BIN"
if [[ ${1:-} == --export ]]; then
    cat > export_presets.cfg <<'CFG'
[preset.0]
name="Linux"
platform="Linux"
runnable=true
export_filter="all_resources"
include_filter=""
exclude_filter=""
export_path=""
[preset.0.options]
binary_format/architecture="x86_64"
CFG
    for mode in debug release; do
        output="$RUNNER_TEMP/$mode"
        mkdir -p "$output"
        timeout 180 "$GODOT_BIN" --headless --export-"$mode" Linux "$output/Game.x86_64" 2>&1 | tee "$output/export.log"
        if grep -Eq '^(ERROR:|SCRIPT ERROR:)' "$output/export.log"; then exit 1; fi
        run_demo "$output/Game.x86_64"
    done
fi
