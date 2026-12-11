# Rule Details: Threading Ports
*Updated: 2026-12-10T23:04:24Z*

Parity records for E128299 to E128325. Each rule is an independent E128
implementation of a rule from `Microsoft.VisualStudio.Threading.Analyzers`
18.13.4. The README carries the consumer description. This page records the
parity status and the divergences from each source rule. The package stays
installed, so each E128 rule and its source rule can report the same line.

The page is separate from [Rule Details: Package Ports](rule-details-package-ports.md)
because that page already exceeds the 250-line guard.

## Source

- Package: Microsoft.VisualStudio.Threading.Analyzers 18.13.4. Its analyzer
  assemblies are code-identical to 18.12.1, so no port changed.
- License: MIT.
- Documentation: https://microsoft.github.io/vs-threading/analyzers/
- Repository: https://github.com/microsoft/vs-threading
- Method: the E128 rules come from the public rule documentation and the
  published test cases. The E128 messages use the house voice, and each
  rule has its own ID.

## Parity Matrix

Every rule reports the same shape as its source or a narrower one. No rule
claims parity.

| E128 rule | Source    | Fix | Status                                   |
| --------- | --------- | --- | ---------------------------------------- |
| E128299   | VSTHRD107 | Yes | Narrower: the fix needs an async context |
| E128300   | VSTHRD200 | Yes | Narrower: skips tests and the type list  |
| E128301   | VSTHRD001 | No  | Narrower: fixed member list              |
| E128302   | VSTHRD002 | No  | Split with E128008                       |
| E128303   | VSTHRD003 | No  | Deliberate subset                        |
| E128304   | VSTHRD004 | Yes | Narrower: discarded shapes only          |
| E128305   | VSTHRD010 | No  | Narrower: one member, small type set     |
| E128306   | VSTHRD011 | No  | Narrower: needs the threading package    |
| E128307   | VSTHRD012 | No  | Narrower: needs the threading package    |
| E128309   | VSTHRD100 | No  | Residual shapes only                     |
| E128310   | VSTHRD101 | No  | Narrower                                 |
| E128311   | VSTHRD102 | No  | Narrower                                 |
| E128312   | VSTHRD103 | Yes | Narrower: no IVsTask, no guard exemption |
| E128313   | VSTHRD104 | No  | Run part only                            |
| E128314   | VSTHRD105 | No  | Same shape, CA2008 is a superset         |
| E128315   | VSTHRD106 | No  | Narrower                                 |
| E128316   | VSTHRD108 | No  | Narrower: four conditional shapes        |
| E128317   | VSTHRD109 | Yes | Narrower: fix declines non-async methods |
| E128318   | VSTHRD110 | No  | Narrower: skips expression lambdas       |
| E128319   | VSTHRD112 | Yes | Narrower: no Visual Basic                |
| E128320   | VSTHRD113 | No  | Narrower: no Visual Basic                |
| E128321   | VSTHRD114 | Yes | Narrower: no Visual Basic                |
| E128322   | VSTHRD115 | Yes | Narrower: parameterless constructor      |
| E128323   | VSTHRD116 | No  | Narrower: no Visual Basic                |
| E128324   | VSTHRD117 | No  | Narrower: no Visual Basic                |
| E128325   | VSTHRD202 | Yes | Narrower: no exception-preserving fix    |

## Divergences

### E128299 to E128307

- E128299 offers the fix only inside an async function. A signature change
  needs a human decision.
- E128300 skips an override, an interface implementation, an operator, `Main`,
  a parameterless `DisposeAsyncCore`, and every test compilation. The
  `DisposeAsyncCore` exemption is an E128 choice and can differ from VSTHRD200.
  The rule does not read the configurable async-type list. The fix renames a
  private method only.
- E128301 uses a fixed member list for `ThreadHelper`, `Dispatcher`, and
  `SynchronizationContext`. It reads no `vs-threading.*.txt` file and skips
  method-group conversions. It registers only when
  `Microsoft.VisualStudio.Threading.JoinableTaskFactory` resolves, the same gate
  E128306 and E128307 use, so a project without the library gets no report.
- E128302 reads no `SyncBlockingMethods.txt` file, proves completion in few
  cases, and has no fix. E128008 keeps `.Result` and `GetAwaiter`. Together the
  two rules split VSTHRD002.
- E128303 is a deliberate subset. A read-only field that another file
  initializes with a completed task is not exempt, because RS1030 forbids the
  cross-tree lookup. A task that a `JoinableTaskFactory` delegate receives as
  an argument is not reported.
- E128304 does not report a discarded chain such as
  `jtf.SwitchToMainThreadAsync().NoThrowAwaitable()`. It reads no
  configuration file.
- E128305 has no transitive caller analysis and no negated-method
  configuration. The default type set holds the `IVs*` interfaces in
  `Microsoft.VisualStudio.Shell.Interop`. A constructor, a field, and a method
  group are not reported. The rule is silent without that namespace unless the
  `.globalconfig` lists types.
- E128306 and E128307 are silent when the project does not reference
  `Microsoft.VisualStudio.Threading`. The source rules still fire there.
  Several shapes are not reported.

### E128309 to E128318

- E128309 reports the async void event-handler methods and local functions.
  E128007 reports the other async void methods, so no declaration carries two
  E128 diagnostics.
- E128312 has no `IVsTask` handling and no completion-guard exemptions. File
  and database receivers are excluded where E128092 and E128093 own them.
- E128313 covers the `JoinableTaskFactory.Run` part of VSTHRD104. E128008 keeps
  the `Task.Result` part.
- E128314 reports `ContinueWith` and `Task.Factory.StartNew`. CA2008 also
  reports `StartNew` on a private `TaskFactory`.
- E128316 takes its default assertion methods from the upstream tests. Only
  `if`, `else`, `while`, and `for` bodies count as conditional.
- E128317 adds the fix. The fix declines a non-async task-returning method.
- E128318 skips an expression-bodied lambda, which MA0134 owns, and a chained
  null-conditional call.

### E128319 to E128325

- E128319 to E128325 do not support Visual Basic.
- E128321 reads each conditional branch and switch arm. CS8603 covers the same
  shape only in nullable-enabled code.
- E128322 is silent for a parameterless constructor.
- E128323 matches CA2259.
- E128324 matches CA2019. A second Info descriptor with the same ID reports a
  default-value initializer.
- E128325 lacks the exception-preserving fix. RCS1174 also reports redundant
  async and await.

## Configuration Keys

E128305 reads three `.globalconfig` keys. Each value is a comma-separated list,
because a semicolon starts a comment in an analyzer config file.

| Key                                  | Purpose                                   |
| ------------------------------------ | ----------------------------------------- |
| `e128_main_thread_affine_types`      | Adds main-thread types to the default set |
| `e128_main_thread_asserting_methods` | Adds synchronous thread checks            |
| `e128_main_thread_switching_methods` | Adds awaited switches to the main thread  |

E128316 and E128317 read the `vs-threading.MainThreadAssertingMethods.txt`
additional file for extra assertion methods.

## Not Ported

| Source rule | Reason                                                         |
| ----------- | -------------------------------------------------------------- |
| VSTHRD013   | The package ships no such rule, only an unused resource string |
| VSTHRD111   | The ConfigureAwait policy keeps the rule at `none`             |

E128308 stays unused.

## Related

- [Porting Third-Party Rules](porting-third-party-rules.md)
- [Overlapping E128 Rules](redundant-rules.md)
- [Analyzer Package Ports](../../decisions/analyzer-package-ports.md)
- [Disabled Rules](disabled-rules.md)
