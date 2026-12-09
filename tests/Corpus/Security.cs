using System;
using System.Security.Cryptography;

namespace Corpus;

internal static class Security
{
    internal static readonly string Secret = "hardcoded-secret-value";

    internal static int RandomIndex()
    {
        return Random.Shared.Next(0, 10);
    }

    internal static byte[] Hash(byte[] data)
    {
        return MD5.HashData(data);
    }
}
