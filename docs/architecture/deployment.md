# Deployment and Delivery: E128.Reference

> **One sentence:** Two GitHub Actions workflows drive delivery: `ci.yml` runs format, build, and test on every push to `main`, on a weekly schedule, and on manual dispatch, and `publish.yml` trusted-publishes the analyzer package to nuget.org when its source changes. The web service ships as a multi-stage Resolute container built with Podman.

*Updated: 2026-12-16T18:11:46Z*

---

## Resource Architecture

```mermaid
graph TB
  dev["push to main, schedule, or dispatch"] --> gh["GitHub"]
  gh --> ci["ci.yml<br/>ubuntu-26.04"]
  gh --> fmtjob["ci.yml format job<br/>ubuntu-26.04"]
  gh --> reljob["ci.yml release job<br/>ubuntu-26.04"]
  gh --> tstjob["ci.yml test job<br/>ubuntu-26.04"]
  gh --> pkgjob["ci.yml package job<br/>ubuntu-26.04"]
  gh --> lint["ci.yml lint job<br/>ubuntu-26.04"]
  gh --> pub["publish.yml<br/>ubuntu-26.04, release environment"]
  fmtjob --> fmt["dotnet format --verify-no-changes"]
  reljob --> bld["dotnet build Release and gates"]
  tstjob --> tst["dotnet build Debug and dotnet test with cobertura coverage"]
  tst --> covgate["coverage gate: 80 percent line and assembly"]
  pkgjob --> pkg["analyzer package guidance fixtures"]
  lint --> shell["shellcheck over every tracked script"]
  lint --> yaml["YAML lint"]
  lint --> guard["guardrail hook references"]
  lint --> leak["gitleaks history scan"]
  pub --> gate["version-exists check against nuget.org"]
  gate -->|new| pack["dotnet pack E128.Analyzers"]
  pack --> push["OIDC to dotnet nuget push"]
  push --> ngorg["nuget.org"]
  docker["Dockerfile, multi-stage Resolute"] --> img["E128.Reference.Web image"]
```

## Infrastructure as Code

No cloud infrastructure as code is present. There is no Terraform, Bicep, or ARM template. The infrastructure artifacts are these:

| Artifact                        | Purpose                                                      |
| ------------------------------- | ------------------------------------------------------------ |
| `Dockerfile`                    | multi-stage Resolute build of the web service                |
| `.github/workflows/ci.yml`      | `format`, `release`, `test`, `package`, and `lint` jobs      |
| `.github/workflows/publish.yml` | analyzer pack and OIDC push                                  |
| `renovate.json`                 | dependency updates with a three-day release age              |
| `scripts/podman.sh`             | local Podman build, test, run, stop, and clean               |
| `nuget.config`                  | source mapping, trusted signers, and the publish age guard   |

## CI/CD Pipeline

### Branch strategy

- Trunk-based on `main`. Work happens on `feature/`, `fix/`, or `refactor/` branches.
- One squashed commit per pull request.
- `ci.yml` triggers on a push to `main`, a weekly schedule, and manual dispatch. A pull request gets no hosted CI run by design, so the local `scripts/check.sh` gate is the only check before the merge.

### The CI jobs on `ubuntu-26.04`

```mermaid
flowchart LR
  co["checkout, SHA pinned"] --> sdk["setup-dotnet 11.0.x"]
  sdk --> cache["restore ~/.nuget/packages"]
  cache --> fmt["format verify"]
  cache --> rel["build Release<br/>gates"]
  cache --> dbg["build Debug"]
  dbg --> tst["test Category=CI<br/>with cobertura coverage"]
  tst --> gate["coverage gate"]
  gate --> up["upload coverage artifact"]
  cache --> pkg["package guidance fixtures"]
```

The `format` job runs `dotnet format ... --verify-no-changes`. The `release` job runs the integrity gate, the version-bump gate, a Release build, and the rule-count policy check. The `test` job builds Debug, runs the CI-category tests with coverage, and fails when line coverage or per-assembly coverage falls below 80 percent. The `package` job runs the package guidance fixtures on main. Locally, the same gate is `scripts/check.sh`, and `scripts/ci.sh` adds the shell lint.

### The `lint` job on `ubuntu-26.04`

Shell lint, YAML lint, catalog checks, guardrail hook reference checks, and a gitleaks history scan share one runner and one full-history checkout.

### `publish.yml`, the analyzer release

- **Trigger**: a push to `main` that touches `src/E128.Analyzers/**` or `src/E128.Analyzers.CodeFixers/**`.
- **Gate**: reads `<Version>` from the csproj and queries the nuget.org flat-container API. It skips a version that nuget.org already carries.
- **Auth**: `id-token: write` plus the `release` environment. The OIDC token is exchanged for a temporary publish key, so no NuGet API key is stored.
- **Steps**: checkout, version check, setup-dotnet, cache, `dotnet pack`, `dotnet nuget push`.

## Provisioning

No environment is provisioned, because there is no cloud footprint. A consuming repository provisions itself by adding the `E128.Analyzers` package reference with `PrivateAssets="all"`.

## Secrets Management

| Secret class             | Handling                                              |
| ------------------------ | ----------------------------------------------------- |
| NuGet publish credential | OIDC short-lived token, never stored                  |
| GitHub Actions versions  | pinned by commit SHA                                  |
| Application secrets      | none, because the reference apps have none            |

`gitleaks` scans the whole history in CI and the staged diff in the pre-commit gate.

## Monitoring and Alerting

| Tool                                     | Tracks                                     |
| ---------------------------------------- | ------------------------------------------ |
| GitHub Actions status                    | build, test, and publish result per push   |
| `GET /health` on the web service         | runtime liveness                           |
| `Microsoft.Testing.Extensions.HangDump`  | hung tests in CI                           |
| `Microsoft.Testing.Extensions.TrxReport` | structured test results                    |
| Coverage artifact and job summary        | line and per-assembly coverage             |
| Renovate                                 | dependency drift and known vulnerabilities |
