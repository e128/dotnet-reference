# Implicit State Machine Rule Negative Examples
*Updated: 2026-11-29T13:57:13Z*

These examples show the E128218 shapes that stay silent. The positive examples
live in [implicit-state-machine-rule-examples.md](implicit-state-machine-rule-examples.md).
The design detail lives in
[implicit-state-machine-rule-design.md](implicit-state-machine-rule-design.md).

## Negative: Reset Only

```csharp
sealed class Flags
{
    private bool _a;
    private bool _b;
    private bool _c;

    public void ToggleA() { _a = !_a; }
    public void ToggleB() { _b = !_b; }
    public void ToggleC() { _c = !_c; }

    public void Reset()
    {
        _a = false;
        _b = false;
        _c = false;
    }
}
```

The members are two-valued, but `Reset` writes the same value to all of them.
The type does not report.

## Negative: External Property Writes

```csharp
sealed class Options
{
    public bool UseCache { get; set; }
    public bool UseRetry { get; set; }
    public bool UseCompression { get; set; }
}

sealed class Loader
{
    public void Configure(Options options)
    {
        options.UseCache = true;
        options.UseRetry = false;
        options.UseCompression = true;
    }
}
```

The type has no internal write, so the internal-write gate keeps it silent.

## Negative: Single Setup Body

```csharp
sealed class Config
{
    private bool _useCache;
    private bool _useRetry;

    public void Configure(bool cache, bool retry)
    {
        _useCache = cache;
        _useRetry = retry;
    }
}
```

The pair has one transition body, so the type stays silent. A three-member
cluster reports by default. Set `e128_state_min_transition_bodies = 2` to
silence it.

## Negative: Nullable Query

```csharp
sealed class Order
{
    public Customer? Customer { get; set; }

    public bool HasActiveCustomer => Customer is not null && Customer.IsActive;
}
```

The condition does not lead to a nested bool conditional, so the record does not
report.

## Negative: Lifecycle Pair Without Vocabulary

```csharp
sealed class Cache
{
    private bool _cacheWarmed;
    private bool _headerParsed;

    public void Warm()
    {
        if (_cacheWarmed)
        {
            return;
        }

        _cacheWarmed = true;
    }

    public void Parse()
    {
        if (_headerParsed)
        {
            return;
        }

        _headerParsed = true;
    }
}
```

Neither name contains a lifecycle stem, so the pair does not report.

