// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace NetWasm.Compiler.Tests;

/// <summary>
/// The null checks in a function as wasm-tools prints it. A check throws where it fails (an eqz, an if, and
/// managed.throw of NullReferenceException's kind, 1) or, above O0, where the function's nested checks share one throw
/// per kind, branches on its eqz to the block whose end calls managed.throw.NullReference. A throw's own test of its
/// exception, which then throws it, is not a check.
/// </summary>
internal sealed partial class PrintedNullChecks
{
    private readonly string? _sharedBlock;

    private PrintedNullChecks(string? sharedBlock) => _sharedBlock = sharedBlock;

    // The checks of a printed function, for its whole text or a part of it such as a loop.
    public static PrintedNullChecks Of(string function) => new(SharedBlock(function));

    public int Count(string text) =>
        Inline().Count(text) + (_sharedBlock is null ? 0 : Branch().Matches(text).Count(match => match.Groups[2].Value == _sharedBlock));

    public bool IsIn(string text) => Count(text) > 0;

    // The label of the block whose end calls managed.throw.NullReference: the printer names each block, loop, if and try
    // by its label on its opening line, and an end or delegate closes the innermost one open.
    private static string? SharedBlock(string function)
    {
        var lines = function.Split('\n').Select(static line => line.Trim()).Where(static line => line.Length > 0).ToArray();
        var open = new Stack<string>();
        for (var index = 0; index < lines.Length; index++)
        {
            if (Opener().Match(lines[index]) is { Success: true } opener)
            {
                open.Push(opener.Groups[1].Value);
            }
            else if ((lines[index] == "end" || lines[index].StartsWith("delegate ", System.StringComparison.Ordinal)) && open.Count > 0)
            {
                var closed = open.Pop();
                if (index + 1 < lines.Length && lines[index + 1] == "call $managed.throw.NullReference") return closed;
            }
        }
        return null;
    }

    [GeneratedRegex(@"i(32|64)\.eqz\s+if ;; label = @\d+\s+i(32|64)\.const 1\s+call \$managed\.throw\s+unreachable\s+end(?!\s+local\.get \d+\s+call \$managed\.throw)")]
    private static partial Regex Inline();

    [GeneratedRegex(@"i(32|64)\.eqz\s+br_if \d+ \(;@(\d+);\)")]
    private static partial Regex Branch();

    [GeneratedRegex(@";; label = @(\d+)$")]
    private static partial Regex Opener();
}
