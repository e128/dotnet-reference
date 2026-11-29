# Implicit State Machine Rule Design
*Updated: 2026-11-29T15:15:28Z*

This file details the E128218 rule in [implicit-state-machine-rule.md](implicit-state-machine-rule.md).
It covers the member rules, the evidence, the registration shape, and the test coverage.

## File Layout

The analyzer is one partial class in four files.
`ImplicitStateMachineAnalyzer.cs` owns registration, family selection, and the
report. The `Recording`, `Evidence`, and `Model` partials own operation
recording, transition math, and evidence state.

## Candidate Members

A bool member is a candidate when all of these hold:

- it is an instance field or auto-property of the analyzed type
- its type is exactly `bool`, not `bool?`
- a field is not `const`, `readonly`, or implicitly declared
- a property has a setter that is not `init`-only
- a property has no accessor body and no expression body
- it is not marked `[Obsolete]`

A property pair with an explicit body joins through its field. The getter must
return one field, and the setter must assign that same field from `value`. The
field is the canonical member, so the pair occupies one cluster slot.

```csharp
sealed class Download
{
    private bool _isRunning;                  // candidate
    private readonly bool _trace;             // removed, cannot change
    public bool IsPaused { get; set; }        // candidate
    public bool IsReady { get => _isRunning; } // removed, no setter
    public bool IsBusy { get => _isRunning; set => _isRunning = value; } // maps to _isRunning
}
```

A bool candidate joins the cluster only when its transitions are not one-way.
The rule tracks the constant value of each write. A member written only to
`true`, or only to `false`, is removed. An unknown write keeps the member.

A nullable member is a candidate when all of these hold:

- it is an instance field or property
- its type is a reference type or `Nullable<T>`
- it is not `static`, `const`, implicitly declared, or `[Obsolete]`
- a property is not an indexer, an abstract member, an override, or an explicit
  interface implementation

## Evidence

### Boolean co-write

A body writes two or more cluster members. The writes must not all carry the
same constant value. One unknown value counts as mixed.

A two-member cluster needs two transition bodies and one body with both `true`
and `false`. The gate separates a real transition pair from one setup method and
from parameter forwarding.

### Boolean co-read

A condition reads two or more cluster members, and at least one of them is
negated. The rule requires a cluster one member larger than the configured
minimum. The rule uses a co-read only when no co-write exists.

Negation covers `!`, `== false`, `!= true`, `is false`, and `is not true`.

### Lifecycle pair

A bool member is a lifecycle flag when every transition write is `true`, it is
read in a condition, and its name contains a lifecycle stem. Two lifecycle flags
form a pair when their write bodies are disjoint. A pair written in one body is
not a separate-site state.

The name check uses the `LifecycleStems` array. The matcher splits a name into
tokens and matches a stem as a token prefix.

### Nullable union

A conditional operation tests a nullable member for `null`. The non-null branch
must contain a nested conditional whose condition reads a `bool` member through
that nullable member. The shape has three outcomes, so it names a state.

The null test accepts `== null`, `!= null`, `is null`, and `is not null`. The
bool read accepts a direct member access and a conditional access.

### Nullable plus bool

A nullable member has at least one null write and one non-null write in a
non-constructor body. A condition then reads it with a bool candidate. The pair
reports when one of the two names contains a lifecycle stem. The read pair marks
absent, present, and terminal states.

### Write forms

A write through `Interlocked.Exchange`, `Interlocked.CompareExchange`, `Volatile.Write`, `Unsafe.AsRef`, or `Unsafe.As` is a transition.
A `ref` local alias records a deferred write that the rule resolves at compilation end.
A second distinct alias target marks the local ambiguous, and the write is dropped.
A `ref` return names its field from the method syntax, so a write through the return joins the evidence.

### Cross-type write

A body in another type can write a bool candidate through a setter. That write
joins the evidence of the owning type, and it keeps the writer as its body key.
The owning type must have at least one recorded write in its own body.

A write inside a property accessor is storage, not a transition. The rule skips
it, so a forwarding pair is counted at its use sites.

### Deferred

Mutual exclusion across every write needs a whole-type data-flow pass. The rule
does not implement it.

## Registration

The rule uses a two-pass shape. The operation actions record evidence, and the
compilation-end action reports.

```csharp
start.RegisterOperationAction(RecordWrite, OperationKind.SimpleAssignment, OperationKind.CompoundAssignment);
start.RegisterOperationAction(RecordRefAlias, OperationKind.VariableDeclarator);
start.RegisterOperationAction(RecordConditionRead, OperationKind.Conditional, OperationKind.Loop);
start.RegisterOperationAction(RecordInvocation, OperationKind.Invocation);
start.RegisterCompilationEndAction(Report);
```

Resolve members with `SymbolEqualityComparer.Default`. Never match a member by
name, with two exceptions. The forwarding detector reads the field name from the
accessor syntax. The lifecycle detector matches a name stem.

A diagnostic analyzer must not call `Compilation.GetSemanticModel`. Read both
options per analyzed type from its declaring file, so a project `.editorconfig`
applies. A loop condition comes from `IWhileLoopOperation` or `IForLoopOperation`.
`IWhileLoopOperation` also covers the `do` loop.

## Options

| Option | Default | Minimum |
| --- | --- | --- |
| `e128_min_state_flags` | `2` | `2` |
| `e128_state_min_transition_bodies` | `1` | `1` |

A consumer raises `e128_min_state_flags` above two to disable the pair
families.

## Test Coverage

The `ImplicitStateMachineAnalyzerTests` class covers these cases. It spans three
partial files, and the branch coverage test files add narrower cases:

| Case | Expected |
| --- | --- |
| Three fields, mixed co-writes | Report |
| Three fields, no evidence | Silent |
| Three fields, separate toggles | Silent |
| Two fields, default minimum | Report |
| Two fields, two unknown bodies | Silent |
| Two fields, one setup body | Silent |
| Two fields, one contrasting body | Report |
| Two fields, reset in the same body | Report |
| Three fields, negated co-read | Report |
| Two fields, negated co-read | Silent |
| Four fields, negated co-read in an `if` | Report |
| Four fields, positive co-read in an `if` | Silent |
| Five fields, negated co-read in a `while` | Report |
| Equality form of a negated co-read | Report |
| `is false` pattern of a negated co-read | Report |
| Reset writes one value to all | Silent |
| Disposal flag plus two state members | Silent |
| Auto-property state | Report |
| Property reset only | Silent |
| Init-only, get-only, and static properties | Silent |
| Abstract properties | Silent |
| External property writes | Silent |
| Forwarding accessor pair | Report |
| Computed property | Silent |
| Forwarding pair, default minimum | Report |
| Cross-type write through a setter | Report |
| Cross-type write with no internal transition | Silent |
| `Volatile.Write` co-write | Report |
| `Interlocked.Exchange` co-write | Report |
| `Interlocked.CompareExchange` co-write | Report |
| `Unsafe.AsRef` co-write | Report |
| `ref` local alias write | Report |
| `ref` local alias read | Report |
| `ref` alias of another instance | Silent |
| `ref` alias reassigned to a second field | Silent |
| `ref` return write | Report |
| `ref` return with two fields | Silent |
| Lifecycle pair written apart | Report |
| Lifecycle pair in one body | Silent |
| Lifecycle pair without vocabulary | Silent |
| Lifecycle flags without reads | Silent |
| Lifecycle flag that takes both values | Silent |
| Nullable union in a nested ternary | Report |
| Nullable union in an `else if` chain | Report |
| Nullable query without a nested branch | Silent |
| Nullable null check without a bool read | Silent |
| Nullable member plus lifecycle bool | Report |
| Nullable member with no null write | Silent |
| Nullable and bool in separate conditions | Silent |
| Nullable pair without lifecycle vocabulary | Silent |
| `readonly`, `const`, and `static` fields | Silent |
| `bool?` members | Silent |
| Record type | Silent for the bool families |
| Mutable struct | Report |
| `readonly` struct | Silent |
| `record struct` | Silent |
| Partial type | Report |
| Generic type | Report |
| Constructor-only writes | Silent |
| Constructor then transitions | Report |
| Lambda writes in separate bodies | Silent |
| Lambda mixed co-write | Report |
| Local function mixed co-write | Report |
| `[Obsolete]` field | Silent |
| Field initializers only | Silent |
| Two transition bodies, option set to two | Report |
| One transition body, default | Report |
| One transition body, option set to two | Silent |
| Labeled corpus: state machines and near misses | Every labeled type matches |

Every test carries `[Trait("Category", "CI")]`. The rule has no code fix, so the
fixed text equals the input text.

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

- [implicit-state-machine-rule.md](implicit-state-machine-rule.md): concept, detector families, contract, and false positive budget
- [implicit-state-machine-rule-examples.md](implicit-state-machine-rule-examples.md): positive snippets
- [analyzer-candidates/catalog.md](analyzer-candidates/catalog.md): candidate ledger and ID
  allocation
- [analyzers/rule-details.md](analyzers/rule-details.md): detection shape for a
  shipped rule
