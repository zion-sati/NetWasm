// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Security.Cryptography;
using System.Text;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal sealed class GeneratedRegexMethodNamer : IGeneratedRegexMethodNamer
{
    public string Name(RegexDeclaration declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        return "Pattern_" + Digest(Identity(declaration));
    }

    public string Name(RegexMember member, RegexDeclaration declaration)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(declaration);
        return $"{(member.Constructs ? "New" : member.Name)}_{Digest($"{string.Join(',', member.Parameters)}\0{Identity(declaration)}")}";
    }

    private static string Identity(RegexDeclaration declaration) =>
        $"{(int)declaration.Options}\0{declaration.HasTimeout}\0{declaration.Pattern}";

    // UTF-16, as a pattern may hold a lone surrogate.
    private static string Digest(string identity) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.Unicode.GetBytes(identity)).AsSpan(0, 16));
}
