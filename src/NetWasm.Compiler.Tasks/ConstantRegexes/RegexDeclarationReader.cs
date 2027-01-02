// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Emit;
using System.Text.RegularExpressions;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal sealed class RegexDeclarationReader : IRegexDeclarationReader
{
    public RegexDeclaration? Read(RegexMember member, ConstantCall call)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(call);
        // A derived class's constructor calls Regex's on itself, which makes no new object.
        if (member.Constructs != (call.Operation == OpCodes.Newobj) || call.Arguments[member.PatternIndex] is not string pattern)
            return null;
        var options = member.OptionsIndex < 0 ? 0 : call.Arguments[member.OptionsIndex];
        return options is int value ? new(pattern, Matching((RegexOptions)value), member.TimeoutIndex >= 0) : null;
    }

    // Compiled changes no match, and NetWasm's only culture is the invariant one, which the generator must be told: it reads
    // the build machine's.
    private static RegexOptions Matching(RegexOptions options) => options & ~RegexOptions.Compiled | RegexOptions.CultureInvariant;
}
