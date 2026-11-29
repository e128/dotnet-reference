# Implicit State Machine Rule Examples
*Updated: 2026-11-29T15:15:28Z*

These examples show the E128218 evidence rules. The design detail lives in
[implicit-state-machine-rule-design.md](implicit-state-machine-rule-design.md).
The concept lives in
[implicit-state-machine-rule.md](implicit-state-machine-rule.md).

## Positive: Bool Cluster

```csharp
sealed class Player
{
    private bool _isIdle;
    private bool _isRunning;
    private bool _isPaused;

    public void Start()  { _isIdle = false; _isRunning = true; }
    public void Stop()   { _isRunning = false; _isIdle = true; }
    public void Pause()  { _isRunning = false; _isPaused = true; }
    public void Resume() { _isPaused = false; _isRunning = true; }
}
```

The rule reports the type. The remedy is one `PlayerState` enum with `Idle`,
`Running`, and `Paused`, plus one transition method.

## Positive: Two-Member Pair

```csharp
sealed class Classifier
{
    public bool IsClassifying { get; set; }
    private bool _cancelRequested;

    public void Run()
    {
        IsClassifying = true;
        _cancelRequested = false;
    }

    public void Cancel() => _cancelRequested = true;
    public void Finish() => IsClassifying = false;
}
```

The rule reports the type. Two transition bodies carry opposite values, and one
body writes both members with different values. A reset later in the same body
does not hide the transition.

## Positive: Auto-Properties

```csharp
sealed class UiState
{
    public bool IsLoading { get; set; }
    public bool HasError { get; set; }
    public bool IsComplete { get; set; }

    public void Load()
    {
        IsLoading = true;
        HasError = false;
        IsComplete = false;
    }

    public void Fail()
    {
        IsLoading = false;
        HasError = true;
        IsComplete = false;
    }

    public void Complete()
    {
        IsLoading = false;
        HasError = false;
        IsComplete = true;
    }
}
```

The rule reports the type. The three auto-properties are two-valued, and each
method mixes the values.

## Positive: Forwarding Accessor Pair

```csharp
sealed class Player
{
    private bool _isRunning;
    private bool _isPaused;

    public bool IsRunning { get => _isRunning; set => _isRunning = value; }
    public bool IsPaused { get => _isPaused; set => _isPaused = value; }

    public void Start() { IsRunning = true; IsPaused = false; }
    public void Pause() { IsRunning = false; IsPaused = true; }
}
```

The rule reports the type. The field is the canonical member, so each pair takes
one cluster slot.

## Positive: Lifecycle Pair

```csharp
sealed class ViewModel
{
    private bool _watching;
    private bool _disposed;

    public void Arm()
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
}
```

The rule reports the type. Both flags take only `true`, are read in a condition,
and are written in different bodies.

## Positive: Nullable Union

```csharp
sealed record Finding(string Cluster, ClashVerdict? Verdict)
{
    internal string Status => Verdict is null
        ? "unjudged"
        : Verdict.IsConflict ? "conflict" : "agree";
}
```

The rule reports the record. The null test leads to a non-null branch that tests
one `bool` member of the value type.

## Positive: Nullable Plus Bool

```csharp
sealed class Adapter
{
    private Watch? _watch;
    private bool _disposed;

    public void Start(Watch watch) => _ = Interlocked.Exchange(ref _watch, watch);
    public void Stop() => _ = Interlocked.Exchange(ref _watch, null);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
    }

    public void OnChange(Watch watch)
    {
        if (_disposed || ReferenceEquals(Volatile.Read(ref _watch), watch))
        {
            return;
        }
    }
}
```

The rule reports the type. The nullable member takes a null and a non-null
value, and one condition reads it with a lifecycle bool.


## Related

- [implicit-state-machine-rule-negative-examples.md](implicit-state-machine-rule-examples-negative.md):
  shapes that stay silent
- [implicit-state-machine-rule.md](implicit-state-machine-rule.md): concept and
  contract
- [implicit-state-machine-rule-design.md](implicit-state-machine-rule-design.md):
  member rules, evidence, and test coverage
