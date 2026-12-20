# Performance Rule Details: Span Loops
*Updated: 2026-12-19T20:06:29Z*

Detection shapes for the element-wise span loop rule E128255. The complete rule
table, the severity, and the code-fix status live in
`src/E128.Analyzers/README.md`.

## E128255: Element-wise span loop

E128255 reports an indexed `for` loop whose single assignment writes
`destination[i] = <expr>` over arrays, `Span<T>`, or `ReadOnlySpan<T>`. The
bound is the length of a source and never the destination.

The binary span shape covers `Add` (`+`), `Multiply` (`*`), `Divide` (`/`), and
`Remainder` (`%`). All three element types must be equal and must be `float` or
`double`. The fix passes the bound owner first and slices the second source to
that length.

The unary shapes cover scalar and boolean operations. `Increment` and
`Decrement` match `source[i] + 1` and `source[i] - 1` with the constant on the
right. `Clamp` matches `Math.Clamp` and `MathF.Clamp` when `min` and `max` read only
literals, locals, parameters, and fields, with no loop index reference and no
increment or decrement expression. `IsNaN` matches `float.IsNaN` and `double.IsNaN`
with a `bool` destination.

`IsPow2` matches `BitOperations.IsPow2` for an `int`, `uint`, `long`, or
`ulong` source with a `bool` destination. `LeadingZeroCount` matches
`BitOperations.LeadingZeroCount` for those integer sources when the destination
element type equals the source. A signed source casts the element to `uint` or
`ulong` inside the call, and the outer cast to the destination type is allowed.
`ConvertTruncating` matches a cast of a `float` or `double` element to an
integral destination.

The unary `Math` and `MathF` shapes map one source to one destination for
`Abs`, `Sin`, `Cos`, `Tan`, `Asin`, `Acos`, `Atan`, `Sinh`, `Cosh`, `Tanh`,
`Exp`, `Log`, `Log2`, `Log10`, `Sqrt`, `Ceiling`, `Floor`, and `Truncate` when
the compilation declares the matching `TensorPrimitives` span overload and the
return type equals the element type. `Round` maps a one-argument call to the two
argument `Round`. A call with a digits argument and no mode emits
`Round(source, digits, MidpointRounding.ToEven, destination)`. A call with both
digits and a mode keeps both. A call with a mode but no digits stays silent.
The scalars must read only literals, locals, parameters, and fields. They cannot
reference the loop index or use an increment or decrement expression.

The rule reuses `IndexedForLoop.TryMatch` and the shared `SpanElementType`
helper. The compilation must declare a matching `TensorPrimitives` member,
either non-generic or generic with the operation type arguments. The fix
emits the matching call and adds the `System` and `System.Numerics.Tensors`
using directives.

The `Clamp` fix assumes `min <= max`. `Math.Clamp` throws for an inverted range,
while `TensorPrimitives.Clamp` on `float` or `double` computes
`Min(Max(x, min), max)`.

The fix applies only when every span operand is an array, because two spans can
overlap partially and `TensorPrimitives` then gives undefined results. A span
operand keeps the report and offers no fix.

`SoftMax` stays silent. It needs a maximum pass, an exponential pass with a
running sum, and a normalization pass. A single-assignment
`exp(source[i]) / sum` loop is equivalent only when `sum` already holds the
shifted exponential sum, which the matcher cannot prove. `DivRem` also stays
silent. The manual shape writes two destinations per iteration, and this rule
requires one assignment per body and one call from the fix.

An offset, a second body statement, or an unsupported destination type stays silent.

## Related
- [rule-details-performance.md](rule-details-performance.md): the main performance rule details
- [rule-details-performance-list-loops.md](rule-details-performance-list-loops.md): E128084, E128135, and E128207
- [performance.md](performance.md): analyzer hot-path rules
