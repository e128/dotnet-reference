# Disabled Analyzer Rules
*Updated: 2026-12-17T13:57:19Z*

The repository runs every analyzer rule at `error`, with the exceptions below.
Each exception conflicts with another enforced rule, needs a file or option
the repository lacks, has a destructive fix, or is a maintainer decision.
`.globalconfig` carries a reason beside each line. The package table and the
default policy live in [Analyzers](../analyzers.md).

## ConfigureAwait Rules

Every `ConfigureAwait` rule stays off by maintainer policy. No rule requires or
forbids `ConfigureAwait`. The bulk `dotnet_analyzer_diagnostic.severity = error`
key reaches every default-on rule. Each `ConfigureAwait` rule therefore needs
its own `none` entry in the root `.globalconfig`:

```
dotnet_diagnostic.CA2007.severity = none
dotnet_diagnostic.MA0004.severity = none
dotnet_diagnostic.RCS1090.severity = none
dotnet_diagnostic.S3216.severity = none
dotnet_diagnostic.VSTHRD111.severity = none
dotnet_diagnostic.xUnit1030.severity = none
```

Never enable one of these rules. Never change source to satisfy one. Add a
`none` entry for any equivalent rule that a new analyzer package brings.

## Rules Not Enabled

| Rule                  | State        | Reason                                                       |
| --------------------- | ------------ | ------------------------------------------------------------ |
| CA2007, MA0004, RCS1090, S3216, VSTHRD111, xUnit1030 | `none` | Maintainer policy. See ConfigureAwait Rules. |
| MA0174                | `none`       | Opposite of MA0175                                           |
| MA0177                | `none`       | Opposite of MA0211                                           |
| MA0214                | `none`       | Opposite of MA0215 and RCS1174                               |
| RCS1002, RCS1004      | `none`       | Opposite of the braces rules                                 |
| RCS1231               | `none`       | E128019 covers it                                            |
| RCS1016               | `none`       | One body style for every member kind. IDE0021 to IDE0027 set it per kind. |
| IDE0048, RCS1123      | `none`       | Oscillate with IDE0046                                       |
| IDE0290               | `none`       | Primary constructors conflict with the immutability order    |
| IDE0210               | `none`       | Top-level statements fix is destructive in format            |
| S1451                 | `none`       | Needs a `headerFormat` option the repo lacks                 |
| SES1003, SES1102, SES1104, SES1108, SES1201, SES1303 to SES1305, SES1402, SES1501, SES1503, SES1509, SES1513 | `none` | Duplicate an E128 or RS0030 owner. Reasons are in `.globalconfig`. |
| MER0001 to MER0022 except MER0023, MER0024 to MER0034, MER0037, MER0039, MER0041 to MER0043, MER0045, MER0047 to MER0050, MER0053, MER0055 to MER0056, MER0059 to MER0060, MER0062 to MER0063 | `none` | The trial keeps reliability and performance rules, and E128327 to E128345 own the ported shapes. Reasons are in `.globalconfig`. |
| PSH1005, PSH1009, PSH1010, PSH1022, PSH1025, PSH1104, PSH1105, PSH1311, PSH1401, PSH1411 | `none` | Duplicate an E128, CA, or RCS owner. Reasons are in `.globalconfig`. |
| PSH1100, PSH1114, PSH1306, PSH1309, PSH1319, PSH1410, SES1406, ZA0503, ZA1602, ZA1705 | `none` | Off by default in the package. Maintainer reviewed 2026-12-17 and did not adopt them. Reasons are in `.globalconfig`. |
| ZA0108 to ZA0111, ZA0201, ZA0205, ZA0301 to ZA0303, ZA0501, ZA0502, ZA0602 to ZA0605, ZA0607, ZA0801, ZA0803, ZA0901, ZA1101, ZA1401, ZA1402, ZA1503 | `none` | Duplicate an E128, PSH, or RCS owner, or target an older TFM. Reasons are in `.globalconfig`. |
| CC002, CC003, CC004, CC013, CC015, CC023, CC024, CC032 | `none` | Duplicate a CA2016, E128, or VSTHRD owner. |
| HCR001, HCR021, HCR022, HCR063, HCR064, HCR087 | `none` | Duplicate an E128, CA2016, or SES owner. HCR087 defers to E128277. |
| CHT001, CHT002, CHT005, CHT008, CHT011 | `none` | Duplicate CA2012, E128008, or RCS1174. |
| CC009                | `none` in the two analyzer projects | The analyzer loops walk one compilation, and the host cancels outside the loop. Set in each project `.editorconfig`. |
| RS0051 to RS0058      | off          | Need `InternalAPI` files                                     |
| RS1020                | off          | Needs `AnalyzerCategories.txt`                               |
| CS1591, RCS0044, RS0017, MA0007, RS1007, RCS0036, S3990, S3992, RCS0027, RCS1223, RS0016, RCS0055, MA0181, S3242, MA0003, RS1015, RCS0062, RS1028, RCS1141, RCS1181, RCS0012, S1067, S3267, RCS0053, RCS0061, S126, RCS0056, MA0045, RCS1146, S3358, S1227, S1200, S4055, S4017, S103, S1192, RCS0054, SS039, S1301, RCS0063, IDE0066, RCS0028, RCS0013, RCS0008, RCS1056, IDE0046, RCS1250, IDE0045, S3240, RCS1211, RCS1111, RCS1031, S4040, RCS1014, RCS1050, MA0136, RCS1238, MA0071 | `none` | Maintainer decision. Some also duplicate or oppose another rule, and RCS1056 throws AD0001. |
| RCS9004               | `none`       | Conflicts with RCS1080. Set in the two analyzer-project `.editorconfig` files only. |
| E128107, E128108      | `suggestion` | The code fix deletes tests. `tests/E128.Analyzers.Tests/.globalconfig` sets `none`. |

The benchmarks project sets CA1515 to `none`, because BenchmarkDotNet needs
public types. It sets E128227 to `none` too, because a benchmark reads a fixed
response from its own in-process app. It sets CC001 to `none`, because
BenchmarkDotNet owns the run loop.

## Related

- [Analyzers](../analyzers.md): the package table and the default policy
- [Package Layout](package-layout.md): the shipped assemblies
- [Analyzer Packages Decision](../../decisions/analyzer-package-adoption.md): the adopted packages
