# Performance Rule Details: List and Reduction Loops
*Updated: 2026-12-20T13:13:01Z*

Detection shapes for the list and reduction loop rules E128084, E128135, and
E128207. The E128084 and E128207 shapes live in `ListGetRangeAnalyzer` and
`ReflectionLookupInLoopAnalyzer`.

## E128084: List copies, indexer loops, and value-type foreach

Flags three `List<T>` shapes.

Flags `list.GetRange(start, count)`. The call allocates an intermediate
`List<T>`. The fix rewrites to
`CollectionsMarshal.AsSpan(list).Slice(start, count).ToArray()` and fires only
when flow analysis proves the receiver non-null. The fix renames `index:` to
`start:` and `count:` to `length:` without moving either argument.

Flags `for (int i = 0; i < list.Count; i++)` when the body only reads `list[i]`.
The fix enumerates `CollectionsMarshal.AsSpan(list)`. The rule stays silent when
the loop mutates the list, writes through the indexer, calls another list
member, or uses the loop variable for another purpose. A body that can run other
code which may resize the list stays silent too.

Flags `foreach` over a `List<T>` with a value-type element when the body only
reads the list through the element. A `foreach` copies value-type elements
through the enumerator. The rule stays silent when the body reads or mutates the
list or can run other code that may resize it. The fix rewrites the loop source
to `CollectionsMarshal.AsSpan(list)` and adds
`System.Runtime.InteropServices` when `CollectionsMarshal` is not in scope. The
analyzer and the fixer share `ListGetRangeAnalyzer.TryMatchForEach`.

### E128135 extension

E128135 also reports a minimum or maximum loop over a `float` or `double`
source. The update must be a simple assignment. The reduction must start at the
neutral value: `MinValue` for a maximum and `MaxValue` for a minimum. The
accumulator must not be read or written between its declaration and the loop,
because the fix writes the reduction into the declaration and removes the loop.

An average loop reads `avg += value / source.Length;` with the same source as
the loop. It starts at numeric zero. The average fix declares a unique local for
the source before the accumulator and guards an empty source with
`source.Length is 0 ? 0 : TensorPrimitives.Average(source)`. The guard is needed
because `TensorPrimitives.Average` throws on an empty span while the loop returns
zero.
The analyzer matches generic overloads such as `Sum<T>`, `Max<T>`, and
`Average<T>`. A standard deviation reduction stays silent, because it needs a
mean pass, a squared-deviation pass, and a square root after the loop. A sum loop
followed by a division keeps the `Sum` report and fix.

## E128207: Reflection lookup inside a loop

Flags a `System.Type` member lookup inside a loop body. Methods: `GetProperty`,
`GetMethod`, `GetField`, `GetMember`, `GetConstructor`, `GetEvent`,
`GetNestedType`, `GetInterface`, `GetGenericArguments`, `GetInterfaces`,
`GetProperties`, `GetMethods`, `GetMembers`, `GetCustomAttributes`.

A lookup that references a loop variable stays silent. So does a lookup with a
call in its receiver or argument, and a lookup in a body-declared local. The
value changes per iteration, so a hoist would be wrong. E128090 owns test
methods.

Exclusions: a `for` loop with a compile-time constant bound.

The fix hoists the lookup into a unique local before the loop and offers no
fix-all. It declines a loop body that writes any local the lookup reads.

## Tests

- `ListGetRangeAnalyzerTests`
- `ListGetRangeCodeFixTests`
- `ListGetRangeForeachAnalyzerTests`
- `ListGetRangeForeachCodeFixTests`
- `ReflectionLookupInLoopAnalyzerTests`
- `ReflectionLookupHoistCodeFixTests`
- `ReflectionLookupWideningAnalyzerTests`
- `ReflectionLookupWideningCodeFixTests`

## Related

- [rule-details-performance.md](rule-details-performance.md): performance rules E128203 to E128210
- [rule-details-performance-hot-path.md](rule-details-performance-hot-path.md): hot-path performance rules E128399 to E128411
- [analyzer-performance.md](../../decisions/analyzer-performance.md): analyzer decision rationale
- [code-fixers-performance.md](../../decisions/code-fixers-performance.md): fixer decision rationale
