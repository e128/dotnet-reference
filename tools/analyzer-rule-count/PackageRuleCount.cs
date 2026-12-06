using System.Collections.Generic;

namespace E128.Tools;

internal sealed record PackageRuleCount(
    string PackageId,
    string Version,
    int Total,
    int AtError,
    int DefaultOnAtError,
    int Promoted,
    int BelowError,
    IReadOnlyList<string> BelowRules);
