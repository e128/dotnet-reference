# Implicit State Machine Rule
*Updated: 2026-11-29T15:15:28Z*

E128218 flags a class or a struct that encodes one state with several members.
The members change together, so their valid combinations are constrained in
scattered code. The rule reports a state cluster, not a defect. A review decides
the remedy.

The implementation lives in the `ImplicitStateMachineAnalyzer` partial files
under `src/E128.Analyzers/Design/`.
The tests live in the `ImplicitStateMachineAnalyzer*Tests*.cs` files under
`tests/E128.Analyzers.Tests/`.
The design detail lives in
[implicit-state-machine-rule-design.md](implicit-state-machine-rule-design.md).

## What The Rule Detects

The rule sees four facts:

- the declarations of instance `bool` members and nullable members
- the writes to those members, including the constant value written
- the conditions that read several members together
- the null tests and the `bool` reads through a nullable value

The rule reports four shapes: a bool cluster, a lifecycle pair, a nullable
union, and a nullable member beside a lifecycle bool. A pair of independent
flags looks like a state variable at one call site. The rule therefore ships at
`Info`, and the repository sets it to `error`.

## Detector Families

| Shape | Signal | Noise | Status |
| --- | --- | --- | --- |
| Boolean member cluster | Several mutable `bool` members are co-written or read in one condition | Medium | Shipped |
| Lifecycle pair | Two monotonic-true `bool` members with lifecycle names are read in conditions and written in different bodies | Low | Shipped |
| Nullable union | A null test leads to a non-null branch that tests one `bool` member of the value type | Low | Shipped |
| Nullable plus bool | A nullable member takes both values, and a condition reads it with a lifecycle `bool` | Medium | Shipped |
| String status field | A `string` field is compared with several literals | Low | Separate candidate |
| Timestamp status bag | Several nullable timestamp fields stand in for one status | High | Rejected |
| Loop-exit flag | A `bool` exists only to break a loop | Covered by IDE0410 | Rejected |
| Async or iterator state machine | The compiler generates the state machine | Not a source defect | Rejected |

## Rule Contract

| Field | Value |
| --- | --- |
| ID | `E128218` |
| Title | State encoded across several members |
| Category | `E128-Design` |
| Severity | `Info` |
| Code fix | None |
| Option | `e128_min_state_flags`, default `2`, minimum `2` |
| Option | `e128_state_min_transition_bodies`, default `1`, minimum `1` |

The rule reads both options per analyzed type from its declaring file, so a
project `.editorconfig` applies. A cluster of two members must have two
transition bodies and one body that writes both `true` and `false`.

The rule has no code fix. The state names and the legal transitions are domain
decisions.

## Evidence

### Boolean co-write

A method writes two or more cluster members with different constant values, or
with one unknown value. The mixed value is the manual form of an enum
assignment.

```csharp
public void Pause()
{
    _isRunning = false;
    _isPaused = true;
}
```

A reset method that writes every member to `false` does not count. That shape is
cleanup, not a transition. A two-member cluster also needs a second transition
body, so a single setup method stays silent.

A write from another type counts when it names a candidate through a setter.

```csharp
public void Pause(Machine machine)
{
    machine.IsRunning = false;
    machine.IsPaused = true;
}
```

The owning type must have at least one recorded write in its own body. This gate
includes constructor and property accessor writes. It keeps a configuration
object out of the report.

### Boolean co-read

A condition reads two or more cluster members, and at least one of them is
negated. The rule requires a cluster one member larger than the configured
minimum. A positive-positive read, such as `_useCache && _useRetry`, is usually
independent switches.

```csharp
if (_isRunning && !_isPaused)
{
    Render();
}
```

### Lifecycle pair

Two `bool` members each take only `true`, are read in a condition, and are
written in different bodies. Both names must contain a lifecycle stem, such as
`dispos`, `watch`, `start`, `stop`, `cancel`, or `load`. A pair written in one
body does not count.

```csharp
private bool _watching;
private bool _disposed;

private void Arm()
{
    if (_watching)
    {
        return;
    }

    _watching = true;
}

public void Dispose()
{
    if (_disposed)
    {
        return;
    }

    _disposed = true;
}
```

### Nullable union

A conditional tests a nullable member for `null`, and the non-null branch tests
one `bool` member of its type. The nested condition names three outcomes.

```csharp
internal string Status => Verdict is null
    ? "unjudged"
    : Verdict.IsConflict ? "conflict" : "agree";
```

A null guard followed by a separate `bool` branch stays silent. A query such as
`Customer is not null && Customer.IsActive` stays silent.

### Nullable plus bool

A nullable member takes a null and a non-null value in the type body. One
condition reads it with a lifecycle `bool` member. The pair marks three states,
such as absent, present, and disposed.

```csharp
if (_disposed || !ReferenceEquals(Volatile.Read(ref _watch), watch))
{
    return;
}
```

### Write forms

A write through `Interlocked.Exchange`, `Interlocked.CompareExchange`,
`Volatile.Write`, `Unsafe.AsRef`, `Unsafe.As`, a `ref` local alias, or a `ref`
return is a transition. The rule resolves a `ref` local alias and a `ref` return
to their field. A ref alias or a ref return with two fields is ignored.

## Scope And Exclusions

The rule analyzes classes, structs, and records. The bool families skip records,
`readonly` structs, interfaces, static classes, and types outside the current
compilation. The nullable families run on records too.

A bool candidate is an instance `bool` field, or a `bool` auto-property with a
setter. A field is excluded when it is `static`, `const`, `readonly`, implicitly
declared, or `[Obsolete]`.

A property pair with a getter and a setter that only read and write one field
shares that field as its canonical member. The pair counts once. A computed
property is outside the bool cluster.

A bool candidate joins the cluster only when its transitions are not one-way. A
member written only to `true`, or only to `false`, is ignored. An unknown write,
such as `_flag = !_flag`, keeps the member.

A write in a constructor, a static constructor, or a destructor is not a
transition. A write inside a property accessor is storage, not a transition. A
write in a lambda or a local function is grouped with that body, not with the
enclosing method.

## Report Shape

- Location: the type identifier.
- Additional location: the first co-write, the first co-read, or the first
  family evidence.
- Message: "`{0}` encodes one state with {1} members: {2}. Use one explicit state
  type and one transition method."

## False Positive Budget

| Shape | Why it fires | Mitigation |
| --- | --- | --- |
| Reset method clears several fields | One body writes several fields | Require a mixed value |
| Two-flag setup method | One body holds the only mixed write | Require two transition bodies for a pair |
| Independent feature switches read together | Several toggled members read in one condition | Co-read threshold and a negated read |
| Lifecycle pair in a helper type | Two one-shot flags read in guards | Require both lifecycle names |
| Nullable query property | A null check leads to a property test | Require a nested `bool` conditional |
| Nullable plus an unrelated flag | One condition reads both | Require a null and a non-null transition |
| Disposal flag plus state fields | Dispose writes both | Ignore one-way fields in the bool cluster |

The repository sets `dotnet_diagnostic.E128218.severity = error` in
`.globalconfig`, so a report fails the build. A consumer keeps the default
`Info`.

## Duplicate Owners

- IDE0410 covers the loop-exit flag in the .NET 11 analyzer set.
- E128048 covers an `if`/`else-if` chain on enum values.
- Sonar S1125 covers a boolean literal comparison.
- No installed rule in the package manifest targets a member cluster.

## Known Gaps

- A computed property is outside the bool cluster.
- A write from another assembly is outside the scope.
- A `ref` alias reassigned to a second member is ignored.
- A `ref` return that selects between two fields is ignored.
- A null guard followed by a separate `bool` branch is outside the nullable
  union family.
- A two-member bool cluster needs a body with both `true` and `false`.
- A lifecycle pair needs both names in the vocabulary.
- A nullable-plus-bool pair needs a null and a non-null write in the type body.

## Related

- [implicit-state-machine-rule-design.md](implicit-state-machine-rule-design.md): field rules, evidence, registration, and test coverage
- [implicit-state-machine-rule-examples.md](implicit-state-machine-rule-examples.md):
  positive and negative snippets
- [analyzer-candidates/catalog.md](analyzer-candidates/catalog.md): candidate ledger and ID
  allocation
- [analyzers/new-analyzer-checklist.md](analyzers/new-analyzer-checklist.md):
  registration, symbol matching, and netstandard2.0 constraints
