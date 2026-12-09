namespace PackageAlign;

internal sealed record PackageChange(string PackageId, string FromVersion, string ToVersion, int Line);
