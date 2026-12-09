# Environment

Props cleanup, pipeline image maintenance, and Dockerfile cache optimization. Run these
after Code Review and before Wrap-Up.

## Props Cleanup

Sweep repository-local `.props` files for redundancies created during setup. Run this
before Lode Audit and Final Verification so both inspect the cleaned configuration.

1. Inventory non-ignored `.props` files, including files created during setup. Compare
   pre-setup contents and step records to identify setup-added entries. When provenance is
   uncertain, retain the entry and report it.
2. Identify redundant additions, such as duplicate unconditional literal properties or
   category modes already covered by an effective global `All` mode. Treat
   `AnalysisMode=All` as redundant only when `AnalysisLevel=latest-all` already supplies
   that mode. Preserve policy values not already satisfied by broader settings,
   `EnableNETAnalyzers`, broader existing analyzer settings, manual edits, and legacy
   blocks. Do not remove pre-existing redundant properties. Text equality alone does not
   prove redundancy across conditions, imports, property expressions, or package items.
3. Before each removal, capture the affected effective settings and analyzer configuration
   for every affected project, target framework, and supported build configuration. Compare
   behavior-driving values and enabled diagnostics, not merely whether a redundant property
   remains defined.
4. Remove one verified redundant setup addition at a time. Preserve formatting and unrelated
   content. Remove an empty property group only when setup created it and no comments
   remain. Add no replacement configuration or suppression.
5. Compare effective settings afterward, then build and test the target. When equivalence or
   checks fail, restore only the cleanup edits, revalidate, and report the rejected cleanup.
   Preserve all earlier setup work. Stop when the restored tree still fails.
6. Record scanned files, removals, retained candidates with reasons, commands, and results
   under `props-cleanup`. When no safe redundancy exists, record a completed sweep with no
   changes. Final Verification still runs against the resulting tree.

## Pipeline Image Maintenance

This step authorizes local edits to existing Azure Pipelines and GitHub Actions files for
confirmed ephemeral hosted Linux jobs. Change only older Ubuntu labels, their demonstrated
compatibility dependencies, and safe pre-build disk cleanup. Create no pipeline or shared
setup framework. Preserve triggers, conditions, test scope, gates, permissions, service
connections, feed identities, packaging behavior, and release or deployment behavior. Edit
host images in those files only when these boundaries hold. Ask about ambiguous changes.
Defer the affected job when scope or compatibility cannot be established. Never run the
cleanup on the developer machine.

1. **Inventory the effective jobs.** Locate tracked pipeline and workflow YAML, local
   templates, and existing cleanup scripts with `fd` and `rg`. Inspect `vmImage`, `pool`,
   `runs-on`, matrices, variables, expressions, `extends`, reusable workflows, and job
   containers. Trace overrides at pipeline, stage, and job scope. Record each effective
   image and architecture with its source `file:line` and owning pipeline definition.
   Validate each pipeline definition independently. One pipeline result does not establish
   another pipeline compatibility, even when they share a template or image. Leave
   self-hosted pools, Windows, macOS, container images, and unresolved expressions
   unchanged. Read accessible external templates through authorized read tools, pinned to
   the ref the pipeline names, and follow each template that they include. Record each file
   read and each file not read. Request access when needed, and never edit another
   repository under this step.
2. **Verify image support.** Read the provider published
   [Azure hosted-image documentation](https://learn.microsoft.com/en-us/azure/devops/pipelines/agents/hosted)
   and [runner-image inventory](https://github.com/actions/runner-images). Check
   `ubuntu-26.04` and `ubuntu-24.04` separately for each provider and architecture. Record
   source URLs, check date, label availability, and migration dates. Do not assume that
   Azure and GitHub share availability or that `ubuntu-latest` has one resolved image during
   rollout. Read the actual runner image version from existing logs when supplied. Scheduled
   hosted-image migration notices are informational. Do not change an image merely to
   silence them.
3. **Select the target.** For each confirmed hosted Ubuntu job independently, prefer
   `ubuntu-26.04` when the provider supports that label and architecture and compatibility
   checks pass. Otherwise use `ubuntu-24.04` when supported and compatible. Do not target or
   retain `ubuntu-22.04`. When neither preferred image is supported or compatible, defer
   that job, record the concrete blocker, and ask for a decision rather than keeping 22.04.
   Use `ubuntu-latest` only when repository policy explicitly selects automatic OS
   migrations. Preserve existing `ubuntu-latest` and newer explicit pins unless the
   requested migration includes them. An older-image hold needs a concrete dependency, an
   owner when known, and follow-up. It is not evidence that the job runs successfully.
4. **Resolve image-dependent compatibility.** Compare the old and target image inventories
   with every step and accessible template. Preserve declared toolchain versions rather than
   adopting preinstalled defaults. Fix confirmed dependencies locally with documented
   equivalents, without blanket task or action upgrades.
   - On hosted Ubuntu 24.04 and later, Mono is not preinstalled. Inspect both
     `NuGetCommand@2` and explicit Mono installation. For supported SDK-style operations, use
     `NuGetAuthenticate@1` with the .NET CLI or `DotNetCoreCLI@2`. Preserve credentials,
     endpoints, input patterns, versioning, symbol packages, conflict handling, and metadata
     behavior. Verify task input names. Tasks are not interchangeable by renaming. Defer
     unsupported custom commands or external-template migrations. A 24.04 pin alone does not
     restore Mono. `DotNetCoreCLI@2` `push` has no skip-duplicate input, and `arguments` does
     not apply to `push`. To keep conflict handling, use `command: custom`, `custom: nuget`,
     and
     `arguments: push <pattern> --source <name> --api-key <placeholder> --skip-duplicate`.
     The `--source` value must be a source name in `nuget.config`, and its feed must match
     the feed the original task named. Mark that conversion unverified until a hosted run
     passes.
   - Use a job-local Python virtual environment when the image marks Python externally
     managed. Install through that environment and invoke its interpreter in subsequent
     steps. Preserve dependency constraints. Do not use `--break-system-packages` or assume
     that `pip install --user` bypasses the restriction.
   - Inspect task and action runtime requirements, declared Node, Java, and .NET versions,
     native packages, and Docker and Testcontainers requirements. Use supported task inputs
     and immutable action pins where repository policy requires them. Preserve security
     scans and their license or token settings. Do not disable Husky or a scanner to make
     migration pass. Require specific evidence before adding apt keyring, AppArmor, Docker,
     or temporary-directory workarounds.
5. **Prepare disk space before builds.** Inspect every confirmed ephemeral hosted Linux
   build job for an existing safe cleanup step, whether or not its image changes. Reuse
   equivalent cleanup. Add a small synchronous step when reviewed unused image toolchains
   can release space. Put it before cache restore, package restore, and image pulls. Put it
   after checkout only when a repository script needs checkout. Verify the hook actual
   order in templates. Names such as post-build hooks do not establish pre-build order. When
   an external template offers no suitable hook, defer that insertion rather than put
   cleanup too late.
   - Log disk space before and after with `df`. Delete only fixed absolute paths whose tools
     the complete job and templates do not use. Record each path and the evidence that it is
     unused. Protect the workspace, agent directories, tool cache, .NET SDKs, credentials,
     security tools, and required compilers or runtimes. No path is universally safe.
     Reject symlink targets or resolved paths outside the reviewed allowlist. Never construct
     a deletion path from an empty or untrusted variable.
   - Use sequential deletion or wait for every worker before proceeding. Propagate deletion
     failures. Use no detached cleanup, `nohup`, swallowed errors, or race with cache save.
     Do not add Docker pruning by default. Preserve required images, caches, and containers.
     When no safe deletion is established, record why cleanup is deferred. Do not invent a
     universal free-space threshold.
   - Keep a few commands inline when sufficient. Otherwise reuse or add one target-local
     shell script. Test ordering, allowlisted paths, and failure propagation with mocked
     destructive commands. Never execute real deletions in local checks. Preserve existing
     cleanup safeguards and do not widen deletion merely to meet a target.
6. **Validate and report boundaries.** Snapshot protected pipeline files before editing.
   Parse YAML with existing tooling, verify provider schemas and task inputs where tools are
   available, inspect focused diffs, and run safe local script syntax and mocked checks. Do
   not reformat unrelated YAML. Missing validation tooling is unverified, not a pass. Install
   nothing for this step. A local build, YAML parse, or template preview does not prove
   hosted compatibility. Do not queue a pipeline, upload a definition, call a template
   preview service, publish a package, deploy, or spend hosted capacity without separate
   developer approval. Record hosted verification as not run until an authorized run
   demonstrates the changed jobs, selected image, and relevant tests. Failed local required
   checks follow existing stop rules. Unresolved pipeline compatibility remains deferred and
   does not block local completion.

Record this step as `pipeline-images`. Include each pipeline and job original and selected
labels, independent validation result, unchanged jobs and reasons, source URLs and dates,
template scope and inaccessible areas, compatibility edits, cleanup paths and placement,
mock checks, changed files, and pending human decisions. Separate local validation status
from hosted verification. `passed` means that the bounded local work was validated. It never
means that hosted jobs passed. With no eligible jobs, record `not run` and the reason. Mark
unresolved jobs or unavailable local validation `deferred`, preserve completed changes, and
continue unrelated setup. Add unresolved job follow-ups to the top human-review links and
actions. A rerun must not duplicate cleanup steps or undo documented compatibility holds.

## Dockerfile Cache Optimization

Run this step after Pipeline Image Maintenance and before Lode Audit. Apply this prompt to
each applicable Dockerfile:

> Review my Dockerfile and optimize it for layer caching. Minimize invalidation so small
> changes do not force full rebuilds.

This step authorizes focused local edits to Dockerfiles and their existing ignore files. It
does not authorize pipeline changes or image publication.

1. **Find build inputs.** Inventory non-ignored Dockerfiles, including files named by
   repository build commands, Compose files, and accessible pipeline definitions. Record each
   build context, Dockerfile-specific or context-root ignore file, target stage, build
   arguments, platforms, and callers. When a context or required input cannot be resolved,
   leave the affected build unchanged and report it for review.
2. **Review cache boundaries.** Identify frequently changed inputs copied before expensive
   restore or install steps. Trace project and solution files, imported MSBuild props and
   targets, package and lock files, and NuGet configuration. Also trace build arguments,
   generated inputs, and files referenced by restore hooks. Consider each supported context
   and target. Do not assume that a project file alone captures restore dependencies.
3. **Make safe local edits.** Move stable dependency inputs before restore and application
   sources after it only when evidence supports equivalent behavior for every affected
   build. Preserve paths, stage outputs, image sources, authentication, secrets handling,
   runtime behavior, and existing checks. Review ignore-file changes against every build
   that shares that context. Never exclude required or security-relevant inputs. Retain
   uncertain cases unchanged. Reuse existing BuildKit features only when all affected
   builders support them. Do not add dependencies, change pipeline definitions, introduce
   remote cache configuration, or create ignore files as part of this step.
4. **Validate and report.** Snapshot each affected Dockerfile and ignore file before
   editing. Inspect the diff and use existing local syntax or configuration checks when
   available. A Docker daemon does not authorize image builds. Ask before running container
   builds or tests, pulling images, or accessing private feeds. If approved, use documented
   commands and identical inputs for the original and edited builds. Warm each version cache
   separately in a disposable copy. Change one representative source file and rebuild each
   version, then check which dependency layers are cached. Do not modify the target tree for
   the cache test. Test cache reuse, not build timings. Benchmarking remains outside this
   workflow. Verify the resulting image and relevant documented checks when authorized.
   Record commands, results, cache evidence, and limitations. Do not claim a cache or timing
   improvement from static inspection alone. If a required validation fails, restore only
   this step verified edits when no concurrent changes occurred, and preserve evidence. If
   validation is unavailable, keep safe edits for human review and mark the affected builds
   `deferred`.

Record this step as `dockerfile-cache`, including examined and unresolved builds, contexts,
changed files, cache boundaries, unchanged candidates and reasons, validations, and pending
decisions. If no Dockerfiles exist, record `not run` and the reason. Add pending decisions to
the report human-review actions. A rerun must not duplicate edits. Broader image
supply-chain review remains in a later stage.
