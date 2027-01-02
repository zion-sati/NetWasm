// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

/// <summary>
/// The C# compiler names what it makes of a method's lambdas, local functions, closures and state machines by the method's
/// place among its type's members, so adding one member renames what follows it. Of <c>&lt;Run&gt;b__4_0</c> the ordinal is 4:
/// the other number counts within the method.
/// </summary>
internal sealed partial class GeneratedNameOrdinalRewriter : IGeneratedNameOrdinalRewriter
{
    public string Rewrite(string name, Func<int, string> method)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(method);
        return name.StartsWith('<')
            ? MethodOrdinal().Replace(name, match => method(int.Parse(match.ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture)))
            : name;
    }

    // Before "_n": a lambda, a local function, a closure class, a cached lambda, a method group cached for a generic
    // method. Alone: a state machine, the class of a generic method's lambdas, a dynamic call site's class.
    [GeneratedRegex(@"(?<=^<.*>[bg]__(?:[^|]*\|)?|^<>c__DisplayClass|^<>9__|^<.*>O__)\d+(?=_\d)|(?<=^<.*>d__|^<>c__|^<>o__)\d+",
        RegexOptions.CultureInvariant)]
    private static partial Regex MethodOrdinal();
}
