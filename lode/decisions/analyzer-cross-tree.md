# Analyzer Decisions: Cross-Tree Symbols

*Updated: 2026-12-14T03:39:01Z*

Rationale removed from source comments. Each section names the type that carried it.
Read this page before you change or delete the matching check.

## CrossTreeSemanticModelAnalyzer
- A symbol that is not a local can declare itself in another file. Its declaring reference then holds a node from another syntax tree. A model method throws for such a node.
- A local, parameter, or range variable symbol stays silent. Each lives in the tree of its use, so the guard has no work to do.
- A method that takes a model but never reads it stays silent. OptionsBindInitAnalyzer reads declaration syntax for a location only. It still checks the tree against the compilation, because ReportDiagnostic rejects a location from another compilation.
- A context parameter counts only when the member reads its model or passes the context on. The context type is found by its public SemanticModel property, so one rule covers every analysis context.
- Any member access named SyntaxTree in the containing type silences the rule. The guard can sit in a caller, as in RecursiveDeleteRootAnalyzer. The cost is a missed report in a type that reads SyntaxTree for another reason.
- A foreach loop reports once, at the first call on the loop variable. Fix All would otherwise insert one guard per call into the same block.
- A lambda parameter that receives the reference, as in a Select over the declaring references, is not read. A later pass can add that shape.
- The rule needs ISymbol, SyntaxReference, and SemanticModel in the compilation. A consumer without Microsoft.CodeAnalysis never reports.
- The 2026-12-01 probe ran the rule over the three analyzer source trees. It reported six sites, and five were true defects that the guard covers. The sixth was OptionsBindInitAnalyzer, which led to the model-use requirement above. A rerun after the narrowing reported nothing.

## OptionsBindInitAnalyzer
- Reports an init accessor at the accessor keyword when the options type is declared in the analyzed compilation.
- Reports at the bind call when the options type comes from a referenced project. A diagnostic location must belong to the analyzed compilation, and a foreign location throws AD0001.
- Keeps one report per bind-target type through the reported set. A second bind call does not repeat the same property list.

Related: [Decision Records](summary.md) explains how to use this page.
