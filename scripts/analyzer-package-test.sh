#!/usr/bin/env bash
# Test the packaged transitive-pinning guidance with MSBuild fixtures.
# Usage: analyzer-package-test.sh [--help]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

if [[ "${1:-}" == "--help" ]]; then
    printf '%s\n' 'Usage: analyzer-package-test.sh' \
        'Test guidance with MSBuild fixtures and local package consumers.'
    exit 0
fi
[[ $# -eq 0 ]] || { err "Unknown argument: $1"; exit 1; }

ROOT="$(find_repo_root)"

# The base analyzer and fixer builds pack into the lowest Roslyn folder. A pin
# that drifts above that band ships an assembly into a folder its host loads,
# and the host rejects it with CS9057. The pin, the folder label, and the
# compiler-host guard must name the same band.
package_version() {
    local project="$1" package="$2"
    dotnet msbuild "$ROOT/src/$project/$project.csproj" -nologo "${DOTNET_SAFEGUARDS[@]}" \
        -getItem:PackageVersion | jq -er --arg package "$package" \
        '.Items.PackageVersion[] | select(.Identity == $package) | .Version'
}

LOWEST_BAND=$(rg -o 'analyzers/dotnet/roslyn([0-9]+\.[0-9]+)/cs' -r '$1' \
    "$ROOT/src/E128.Analyzers/E128.Analyzers.csproj" | sort -V | head -1)
GUARD_BAND=$(rg 'VersionLessThan' "$ROOT/src/E128.Analyzers/build/E128.Analyzers.targets" |
    rg -o "'[0-9]+\.[0-9]+'" | tr -d "'")
[[ -n "$LOWEST_BAND" && "$GUARD_BAND" == "$LOWEST_BAND" ]] || {
    err "The package folder band is '$LOWEST_BAND' and the host guard band is '$GUARD_BAND'. They must match."
    exit 1
}

verify_roslyn_band() {
    local project="$1" package="$2" pin
    pin=$(package_version "$project" "$package") || {
        err "No $package version resolved for $project"
        exit 1
    }
    if [[ "${pin%.*}" != "$LOWEST_BAND" ]]; then
        err "$project packs $package $pin into roslyn$LOWEST_BAND. A host on that band fails with CS9057."
        exit 1
    fi
    ok "$project pins $package $pin in roslyn$LOWEST_BAND"
}

verify_roslyn_band E128.Analyzers Microsoft.CodeAnalysis.CSharp
verify_roslyn_band E128.Analyzers.CodeFixers Microsoft.CodeAnalysis.CSharp.Workspaces

mkdir -p "$ROOT/.claude/tmp"
FIXTURE="$(mktemp -d "$ROOT/.claude/tmp/analyzer-package-test.XXXXXX")"
trap 'rm -rf "${FIXTURE:?}"' EXIT
mkdir -p "$FIXTURE/feed"
printf '%s\n' '<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>
  <ItemGroup>
    <PackageVersion Include="E128.Analyzers" Version="1.0.0" />
  </ItemGroup>
</Project>' > "$FIXTURE/Directory.Packages.props"
printf '%s\n' '<configuration><packageSources><clear /></packageSources></configuration>' > "$FIXTURE/NuGet.Config"

PROJECT="$FIXTURE/Consumer.csproj"
MESSAGE='E128.Analyzers: Transitive pinning can add dependencies to your published package.'
GUIDANCE='https://github.com/e128/dotnet-reference/blob/main/src/E128.Analyzers/README.md#transitive-pinning-guidance'
PASSED=0

printf '%s\n' '<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
    <CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled>
    <IsPackable>true</IsPackable>
  </PropertyGroup>
  <Import Project="$(E128PackageTargets)" />
  <Target Name="Pack" />
  <Target Name="Build" />
</Project>' > "$PROJECT"

run_case() {
    local name="$1" expected="$2" target="$3" output remainder
    shift 3
    if ! output=$(dotnet msbuild "$PROJECT" -nologo -verbosity:normal -warnAsError \
        "${DOTNET_SAFEGUARDS[@]}" "-target:$target" \
        "-p:E128PackageTargets=$ROOT/src/E128.Analyzers/build/E128.Analyzers.targets" \
        -p:ImportDirectoryBuildProps=false -p:ImportDirectoryBuildTargets=false \
        -p:NuGetAudit=false \
        "-p:RestoreSources=$FIXTURE/feed" "-p:RestorePackagesPath=$FIXTURE/packages" \
        "-p:RestoreConfigFile=$FIXTURE/NuGet.Config" "$@" 2>&1); then
        err "$name: MSBuild failed"
        printf '%s\n' "$output"
        exit 1
    fi
    if [[ "$expected" == 1 ]]; then
        remainder="${output#*"$MESSAGE"}"
        if [[ "$output" != *"$MESSAGE"* || "$remainder" == *"$MESSAGE"* || "$output" != *"$GUIDANCE"* ]]; then
            err "$name: expected one guidance message and its documentation link"
            printf '%s\n' "$output"
            exit 1
        fi
    elif [[ "$output" == *"$MESSAGE"* ]]; then
        err "$name: unexpected guidance message"
        printf '%s\n' "$output"
        exit 1
    fi
    PASSED=$((PASSED + 1))
    ok "$name"
}

run_case 'Enabled pinning' 1 Pack
run_case 'Case-insensitive properties' 1 Pack -p:CentralPackageTransitivePinningEnabled=TRUE -p:IsPackable=TRUE
run_case 'Pinning disabled' 0 Pack -p:CentralPackageTransitivePinningEnabled=false
run_case 'Pinning unset' 0 Pack -p:CentralPackageTransitivePinningEnabled=
run_case 'Central management disabled' 0 Pack -p:ManagePackageVersionsCentrally=false
run_case 'Central management unset' 0 Pack -p:ManagePackageVersionsCentrally=
run_case 'Non-packable project' 0 Pack -p:IsPackable=false
run_case 'Dependencies suppressed' 0 Pack -p:SuppressDependenciesWhenPacking=true
run_case 'Design-time build' 0 Pack -p:DesignTimeBuild=true
run_case 'Ordinary build' 0 Build
run_case 'Pack without build' 1 Pack -p:NoBuild=true
cp "$PROJECT" "$FIXTURE/Consumer.vbproj"
PROJECT="$FIXTURE/Consumer.vbproj"
run_case 'Non-C# project' 0 Pack

# Use the production packaging metadata so a missing outer-build asset fails the test.
PACKAGE_PATH=$(dotnet msbuild "$ROOT/src/E128.Analyzers/E128.Analyzers.csproj" \
    -nologo "${DOTNET_SAFEGUARDS[@]}" -getItem:None | \
    jq -er '.Items.None[] | select(.Identity == "build/E128.Analyzers.targets" and .Pack == "true") | .PackagePath')
[[ -n "$PACKAGE_PATH" ]] || { err 'The package target has no packaging path'; exit 1; }
PROJECT="$FIXTURE/Package.csproj"
printf '%s\n' '<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <PackageId>E128.Analyzers</PackageId>
    <Configuration>Release</Configuration>
    <NoBuild>true</NoBuild>
    <PackageReadmeFile>README.md</PackageReadmeFile>
    <IncludeBuildOutput>false</IncludeBuildOutput>
    <SuppressDependenciesWhenPacking>true</SuppressDependenciesWhenPacking>
    <NoPackageAnalysis>true</NoPackageAnalysis>
  </PropertyGroup>
  <ItemGroup>
    <None Include="README.md" Pack="true" PackagePath="/" />' \
    "    <None Include=\"\$(E128PackageTargets)\" Pack=\"true\" PackagePath=\"$PACKAGE_PATH\" />" \
    '  </ItemGroup>
</Project>' > "$PROJECT"
printf '%s\n' 'Package fixture.' > "$FIXTURE/README.md"
run_case 'Package build assets' 0 Pack -restore "-p:PackageOutputPath=$FIXTURE/feed"
[[ -f "$FIXTURE/feed/E128.Analyzers.1.0.0.nupkg" ]] || \
    { err 'SDK pack did not produce the expected package'; exit 1; }

mkdir -p "$FIXTURE/consumer"
printf '%s\n' '<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
    <CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled>
    <IsPackable>true</IsPackable>
    <Configuration>Release</Configuration>
    <IncludeBuildOutput>false</IncludeBuildOutput>
    <NoPackageAnalysis>true</NoPackageAnalysis>
    <PackageReadmeFile>README.md</PackageReadmeFile>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="E128.Analyzers" PrivateAssets="all" />
    <None Include="README.md" Pack="true" PackagePath="/" />
  </ItemGroup>
</Project>' > "$FIXTURE/consumer/Shared.props"
printf '%s\n' 'Consumer fixture.' > "$FIXTURE/consumer/README.md"

# Write a consumer project that imports the shared settings after the SDK props.
write_consumer() {
    PROJECT="$FIXTURE/consumer/$1.csproj"
    printf '%s\n' '<Project Sdk="Microsoft.NET.Sdk">' '  <PropertyGroup>' \
        "    <$2>$3</$2>" '  </PropertyGroup>' \
        '  <Import Project="Shared.props" />' '</Project>' > "$PROJECT"
}

write_consumer Single TargetFramework net11.0
run_case 'Single-target package consumer without build' 1 Pack -restore -p:NoBuild=true
run_case 'Single-target package consumer with build' 1 Pack -p:NoBuild=false
write_consumer Multi TargetFrameworks 'net11.0;net11.0-browser'
run_case 'Multi-target package consumer without build' 1 Pack -restore -p:NoBuild=true
run_case 'Multi-target package consumer with build' 1 Pack -p:NoBuild=false
run_case 'Multi-target dependencies suppressed' 0 Pack -p:SuppressDependenciesWhenPacking=true
run_case 'Multi-target ordinary build' 0 Build

# A packaged analyzer must load and fire in a real consumer build. The guidance
# fixtures pack only the targets file, so they never run a rule.
E2E_FEED="$FIXTURE/e2e-feed"
E2E_CONSUMER="$FIXTURE/e2e-consumer"
E2E_VERSION="9.9.9-e2e"
mkdir -p "$E2E_FEED" "$E2E_CONSUMER"

if ! dotnet pack "$ROOT/src/E128.Analyzers/E128.Analyzers.csproj" \
    -c Release -o "$E2E_FEED" "-p:Version=$E2E_VERSION" \
    "${DOTNET_SAFEGUARDS[@]}" -clp:ErrorsOnly > /dev/null 2>&1; then
    err "Failed to pack E128.Analyzers for the consumer fixture"
    exit 1
fi

printf '%s\n' '<configuration><packageSources><clear /></packageSources></configuration>' \
    > "$FIXTURE/e2e.NuGet.Config"
printf '%s\n' '<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>
  <ItemGroup>
    <PackageVersion Include="E128.Analyzers" Version="'"$E2E_VERSION"'" />
  </ItemGroup>
</Project>' > "$E2E_CONSUMER/Directory.Packages.props"
printf '%s\n' '<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <LangVersion>preview</LangVersion>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="E128.Analyzers" PrivateAssets="all" />
  </ItemGroup>
</Project>' > "$E2E_CONSUMER/Consumer.csproj"
printf '%s\n' 'using System;

internal static class Violation
{
    internal static DateTime Now() => DateTime.Now;
}' > "$E2E_CONSUMER/Violation.cs"
printf '%s\n' 'internal closed class Shape { }
internal sealed class Circle : Shape { }
internal sealed class Square : Shape { }

internal static class Switcher
{
    internal static int Count(Shape shape) => shape switch
    {
        Circle => 1,
        Square => 2,
        _ => 0
    };
}' > "$E2E_CONSUMER/UnionViolation.cs"

verify_diagnostic() {
    local diagnostic="$1" consumer="$2"
    if [[ "$OUTPUT" != *"error $diagnostic:"* ]]; then
        err "$consumer did not report $diagnostic"
        printf '%s\n' "$OUTPUT"
        exit 1
    fi
}

check_analyzer_load() {
    local consumer="$1"
    if printf '%s\n' "$OUTPUT" | rg '(^|[[:space:]])(CS8032|CS8034|CS8035|CS9057|AD0001):'; then
        err "$consumer reported an analyzer load or execution error"
        exit 1
    fi
}

if OUTPUT=$(cd "$E2E_CONSUMER" && dotnet build Consumer.csproj -c Release \
    "${DOTNET_SAFEGUARDS[@]}" \
    -p:ImportDirectoryBuildProps=false -p:ImportDirectoryBuildTargets=false \
    -p:NuGetAudit=false \
    "-p:RestoreSources=$E2E_FEED" \
    "-p:RestorePackagesPath=$FIXTURE/e2e-packages" \
    "-p:RestoreConfigFile=$FIXTURE/e2e.NuGet.Config" 2>&1); then
    err "The packaged analyzer did not fail the consumer build"
    printf '%s\n' "$OUTPUT"
    exit 1
fi

check_analyzer_load '.NET 11 consumer'
verify_diagnostic E128003 '.NET 11 consumer'
verify_diagnostic E128220 '.NET 11 consumer'

PASSED=$((PASSED + 1))
ok 'Packaged base and union analyzers fire in a .NET 11 consumer build'

# A dropped or mis-pathed asset merges green without this listing check. The
# union assembly needs Roslyn 5.12, so it appears in the newer folder only.
NUPKG="$E2E_FEED/E128.Analyzers.$E2E_VERSION.nupkg"
ENTRIES="$(unzip -Z1 "$NUPKG")"
for entry in \
    analyzers/dotnet/roslyn5.9/cs/E128.Analyzers.dll \
    analyzers/dotnet/roslyn5.9/cs/E128.Analyzers.CodeFixers.dll \
    analyzers/dotnet/roslyn5.12/cs/E128.Analyzers.dll \
    analyzers/dotnet/roslyn5.12/cs/E128.Analyzers.CodeFixers.dll \
    analyzers/dotnet/roslyn5.12/cs/E128.Analyzers.Union.dll \
    build/E128.Analyzers.targets \
    buildMultiTargeting/E128.Analyzers.targets \
    lib/netstandard2.0/_._ \
    LICENSE \
    README.md; do
    printf '%s\n' "$ENTRIES" | rg -qxF -- "$entry" || { err "The package is missing $entry"; exit 1; }
done
if printf '%s\n' "$ENTRIES" | rg -i '(^analyzers/dotnet/(cs/|roslyn5\.9/cs/E128\.Analyzers\.Union\.dll$)|^(lib|ref|runtimes)/.*\.dll$|(^|/)([^/]*\.globalconfig|\.editorconfig|Directory\.Build\.(props|targets)|BannedSymbols\.txt)$)'; then
    err 'The package contains an unexpected compiler asset, runtime assembly, or repository policy file'
    exit 1
fi
NUSPEC="$(unzip -p "$NUPKG" E128.Analyzers.nuspec)"
if printf '%s\n' "$NUSPEC" | rg -q '<dependency[[:space:]>]'; then
    err 'The analyzer package declares dependencies'
    exit 1
fi
PASSED=$((PASSED + 1))
ok 'Package carries every analyzer asset in its Roslyn folders'

# The package holds one folder per host band. Nothing else builds a consumer
# on the lower band, so a broken 5.9 asset ships silently. The leg needs the
# .NET 10 SDK. CI installs it. A workstation without it skips the leg.
if dotnet --list-sdks | rg -q '^10\.'; then
    E2E_NET10="$FIXTURE/e2e-net10"
    mkdir -p "$E2E_NET10"
    cp "$E2E_CONSUMER/Directory.Packages.props" "$E2E_CONSUMER/Violation.cs" "$E2E_NET10/"
    printf '%s\n' '{"sdk":{"version":"10.0.100","rollForward":"latestFeature","allowPrerelease":false}}' \
        > "$E2E_NET10/global.json"
    printf '%s\n' '<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="E128.Analyzers" PrivateAssets="all" />
  </ItemGroup>
</Project>' > "$E2E_NET10/Consumer.csproj"

    if OUTPUT=$(cd "$E2E_NET10" && dotnet build Consumer.csproj -c Release \
        "${DOTNET_SAFEGUARDS[@]}" \
        -p:ImportDirectoryBuildProps=false -p:ImportDirectoryBuildTargets=false \
        -p:NuGetAudit=false \
        "-p:RestoreSources=$E2E_FEED" \
        "-p:RestorePackagesPath=$FIXTURE/e2e-packages" \
        "-p:RestoreConfigFile=$FIXTURE/e2e.NuGet.Config" 2>&1); then
        err "The packaged analyzer did not fail the .NET 10 consumer build"
        printf '%s\n' "$OUTPUT"
        exit 1
    fi

    check_analyzer_load '.NET 10 consumer'
    verify_diagnostic E128003 '.NET 10 consumer'

    PASSED=$((PASSED + 1))
    ok 'Packaged roslyn5.9 analyzer fires in a .NET 10 consumer build'
else
    printf '%s\n' 'skip: .NET 10 SDK not installed, roslyn5.9 consumer leg'
fi

ok "$PASSED package guidance tests passed"
