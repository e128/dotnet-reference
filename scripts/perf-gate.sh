#!/usr/bin/env bash
# Run the analyzer package benchmark and compare it with the committed baseline.
# Usage: perf-gate.sh [--update] [--runner container|host] [--compare-only] [--runs N]
#                     [--results DIR] [--baseline FILE] [--json] [--help]
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

ROOT="$(find_repo_root)"
TOOL="$ROOT/tools/perf-gate/Program.cs"
BASELINE="$ROOT/benchmarks/baselines/package-analyzers.json"
RESULTS="$ROOT/artifacts/perf-gate/results"
BUILD="$ROOT/artifacts/perf-gate/build"
FILTER="*PackageAnalyzerBenchmarks*"
RUNNER="container"
RUNS=3
UPDATE=false
COMPARE_ONLY=false
JSON=false

while [[ $# -gt 0 ]]; do
    case "$1" in
        --update)       UPDATE=true ;;
        --runner)       RUNNER="${2:?--runner requires a value}"; shift ;;
        --runs)         RUNS="${2:?--runs requires a value}"; shift ;;
        --compare-only) COMPARE_ONLY=true ;;
        --results)      RESULTS="${2:?--results requires a value}"; shift ;;
        --baseline)     BASELINE="${2:?--baseline requires a value}"; shift ;;
        --json)         JSON=true ;;
        --help)
            echo "Usage: perf-gate.sh [--update] [--runner container|host] [--compare-only]"
            echo "                     [--runs N] [--results DIR] [--baseline FILE] [--json]"
            echo "  Run the PackageAnalyzerBenchmarks short job and compare with the baseline."
            echo "  Allocation over 1% above the baseline fails. Time growth warns only."
            echo "  The tool keeps the lowest-allocation result from the N runs."
            echo ""
            echo "Options:"
            echo "  --update             Run benchmarks and write a new baseline"
            echo "  --runner container   Run Linux benchmarks in the podman SDK container (default)"
            echo "  --runner host        Run benchmarks on the host Linux runtime"
            echo "  --runs N             Number of short benchmark runs (default: 3)"
            echo "  --compare-only       Reuse existing results and skip the benchmark run"
            echo "  --results DIR        Results directory (default: artifacts/perf-gate/results)"
            echo "  --baseline FILE      Baseline JSON (default: benchmarks/baselines/package-analyzers.json)"
            echo "  --json               Print the comparison as JSON"
            echo "  --help               Show this help"
            exit 0
            ;;
        *) err "Unknown flag: $1"; exit 1 ;;
    esac
    shift
done

case "$RUNNER" in
    container|host) ;;
    *) err "Unknown runner: $RUNNER (use container or host)"; exit 1 ;;
esac
if [[ ! "$RUNS" =~ ^[1-9][0-9]*$ ]]; then
    err "--runs must be a positive integer"
    exit 1
fi

runtime_id() {
    local arch
    case "$(uname -m)" in
        arm64|aarch64) arch="arm64" ;;
        x86_64|amd64) arch="x64" ;;
        *) arch="$(uname -m)" ;;
    esac
    if [[ "$RUNNER" == container ]]; then
        printf 'linux-%s\n' "$arch"
    else
        printf '%s-%s\n' "$(uname -s | tr '[:upper:]' '[:lower:]')" "$arch"
    fi
}

run_container_benchmarks() {
    local image="${E128_PERF_IMAGE:-mcr.microsoft.com/dotnet/sdk:11.0-resolute}"
    local container_root="/work"
    local container_build="$container_root/artifacts/perf-gate/build"
    local relative_results="${RESULTS#"$ROOT"/}"
    local exe="$container_build/bin/E128.Benchmarks/release/E128.Benchmarks"
    local run_index

    if [[ "$relative_results" == "$RESULTS" ]]; then
        err "--results must be inside the repository for --runner container"
        return 1
    fi

    if ! command -v podman > /dev/null 2>&1; then
        err "podman is required for --runner container. Install podman or pass --runner host."
        return 1
    fi

    info "Building E128.Benchmarks in the Linux container..."
    if ! podman run --rm --cpus 4 --memory 4g \
        -v "$ROOT:$container_root:Z" \
        -v "e128-perf-nuget:/root/.nuget/packages" \
        -w "$container_root" \
        "$image" \
        dotnet build benchmarks/E128.Benchmarks/E128.Benchmarks.csproj \
        -c Release "--property:ArtifactsPath=$container_build" \
        -nodeReuse:false -p:UseSharedCompilation=false --nologo -clp:ErrorsOnly; then
        err "Container build failed."
        return 1
    fi

    for ((run_index = 1; run_index <= RUNS; run_index++)); do
        info "Running PackageAnalyzerBenchmarks short job in the Linux container ($run_index/$RUNS)..."
        podman run --rm --cpus 4 --memory 4g \
            -v "$ROOT:$container_root:Z" \
            -v "e128-perf-nuget:/root/.nuget/packages" \
            -w "$container_root" \
            "$image" \
            "$exe" --gate --filter "$FILTER" -e JSON \
            --artifacts "$container_root/$relative_results/run-$run_index" || return 1
    done
}

run_host_benchmarks() {
    local exe="$BUILD/bin/E128.Benchmarks/release/E128.Benchmarks"
    local run_index

    info "Building E128.Benchmarks for the host..."
    if ! dotnet build "$ROOT/benchmarks/E128.Benchmarks/E128.Benchmarks.csproj" \
        -c Release "--property:ArtifactsPath=$BUILD" \
        -nodeReuse:false -p:UseSharedCompilation=false --nologo -clp:ErrorsOnly; then
        err "Host build failed."
        return 1
    fi

    for ((run_index = 1; run_index <= RUNS; run_index++)); do
        info "Running PackageAnalyzerBenchmarks short job on the host ($run_index/$RUNS)..."
        mkdir -p "$RESULTS/run-$run_index"
        "$exe" --gate --filter "$FILTER" -e JSON --artifacts "$RESULTS/run-$run_index" || return 1
    done
}

if [[ "$COMPARE_ONLY" == false ]]; then
    rm -rf "$BUILD"
    rm -rf "${RESULTS:?}"
    mkdir -p "$RESULTS"

    if [[ "$RUNNER" == container ]]; then
        run_container_benchmarks || exit 1
    else
        run_host_benchmarks || exit 1
    fi
fi

RUNTIME="$(runtime_id)"

if [[ "$UPDATE" == true ]]; then
    TIMESTAMP="$("$ROOT/scripts/ts.sh")"
    COMMIT="$(git -C "$ROOT" rev-parse --short HEAD 2>/dev/null || echo unknown)"
    exec dotnet run "$TOOL" -- write-baseline \
        --results "$RESULTS" --output "$BASELINE" \
        --runtime "$RUNTIME" --commit "$COMMIT" --timestamp "$TIMESTAMP"
fi

ARGS=(compare --baseline "$BASELINE" --results "$RESULTS" --runtime "$RUNTIME")
if [[ "$JSON" == true ]]; then
    ARGS+=(--json)
fi
exec dotnet run "$TOOL" -- "${ARGS[@]}"
