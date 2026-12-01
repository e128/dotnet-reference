# Unsafe Best-Practices Sweep
*Updated: 2026-12-01T03:51:52Z*

This sweep reads the .NET unsafe-code best-practices document
(`learn.microsoft.com/dotnet/standard/unsafe-code/best-practices`) against the
repository on 2026-11-25. It covers two questions. Does the shipped code break
the document? Does each E128 unsafe rule detect what the document asks for?

## Code Audit Result

The reference code contains no unsafe construct. `rg` finds no `unsafe` block,
pointer type, `stackalloc`, `ArrayPool`, `MemoryPool`, `MemoryMarshal`,
`GCHandle`, `Marshal` call, or `DllImport` in `src/E128.Reference.Core`,
`src/E128.Reference.Web`, `src/E128.Reference.Cli`, or `benchmarks/`. No project
sets `AllowUnsafeBlocks`. The unsafe rules therefore never fire on this
repository. The audit moved to the analyzers, which are the shipped product.

## Remaining Limits

The sweep found eight correctness defects in the unsafe rules, and every one is
fixed in the current source. The `nint` and `IntPtr` blittability recursion, the
silent `Unsafe.As` to a reference type, the `stackalloc` guard that only names
the length, the element size under-count, the `Unsafe.AsPointer` escape, and the
delegate lifetime root are covered in [Shipped Fixes](#shipped-fixes). These
limits still hold:

- E128137 resolves the reflection receiver from `typeof(T)`, from
  `value.GetType()`, or from a local initialized with either. A parameter or a
  field receiver stays silent.
- E128112 skips a pair of unmanaged struct types whose size needs layout
  computation, so a same-size struct reinterpretation of that kind does not
  report.
- E128136 reports every pointer parameter of a method that also takes an integer
  and never exempts an interop signature. A `[DllImport]` method cannot take a
  span, so `Copy(int* src, int* dst, int count)` reports twice.
- E128129 cannot infer the type behind a plain `void*` argument, so a block move
  of two `void*` values stays out of reach.
- The tests pass unsafe source as strings, and no test project sets
  `AllowUnsafeBlocks`. The unsafe rules never run against compiled unsafe code
  in this repository.
- The coverage table in [unsafe-code.md](../unsafe-code.md) lists a guidance
  item as covered when the rule only covers part of it. Items 1, 2, 5, and 6
  need that distinction.

## Shipped Fixes

Each change has a test. The tests are `Silent_WhenTheTypeIsNint` in the E128118
and E128139 test classes, the cases in the E128109, E128112, E128125, E128128,
E128129, and E128137 test classes, and `NoFix_WhenTheTargetIsAReferenceType` for
the E128112 fix.

| Rule    | Behavior                                                                      |
| ------- | ----------------------------------------------------------------------------- |
| E128118 | `Blittability` treats `IntPtr` and `UIntPtr` as blittable and never recurses  |
| E128112 | Reports a reference type source or target                                     |
| E128109 | Reads the guard bound, not the identifier presence                            |
| E128109 | Sizes an enum, a pointer, `nint`, and an unmanaged struct from its real width |
| E128125 | Reports a pointer that returns or stores into a field                         |
| E128128 | Roots the delegate only through a store, a keep-alive, or a pin               |
| E128137 | Accepts a `GetType()` receiver next to `typeof`                               |
| E128129 | Covers `Unsafe.Write`, `WriteUnaligned`, and the block moves                  |

## Candidates

Both shapes shipped in the 2026-11-27 batch.

| Pattern                                                           | Score | Rule    |
| ----------------------------------------------------------------- | ----- | ------- |
| A retained `Memory<T>` slice is used after its owner is disposed  | 3/5   | E128260 |
| A padded struct is copied byte-wise through a marshal API          | 3/5   | E128261 |

The `Unsafe.As` reference shape shipped inside E128112. The `fixed` pointer
escape shape shipped inside E128125. The write barrier shape shipped inside
E128129. Their rows left the register.

E128162 owns the direct use-after-dispose form of a memory owner, and IDISP016
also fires. E128260 covers the retained-slice form that links `owner.Memory` to
a later read. E128261 covers the explicit-layout padded struct. The reflection
write to a static readonly field shipped as E128254. See [catalog.md](catalog.md)
and [rule-details-candidates-batch.md](../analyzers/rule-details-candidates-batch.md).

## Declined

- Cross-thread access to a local. The compiler cannot see the thread boundary,
  and the shape is rare. The gap stays documented.
- A missing `GC.KeepAlive`. The object lifetime is not visible at the call
  site. The shape needs dataflow across a native call, which Roslyn does not
  model.

## Related

- [index.md](index.md): the open register
- [catalog.md](catalog.md): the shipped rules
- [skipped-decisions.md](skipped-decisions.md): every declined shape
- [../unsafe-code.md](../unsafe-code.md): the policy and the coverage map
