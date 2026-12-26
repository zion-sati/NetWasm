// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Globalization;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.CallReplacements;

public sealed class CallReplacementListReader : ICallReplacementListReader
{
    public ImmutableArray<CallReplacement> Read(string text, string name)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(name);
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        if (lines[0] != CallReplacementListFormat.Header)
            throw Invalid(name, 1, $"must be '{CallReplacementListFormat.Header}'");
        var replacements = ImmutableArray.CreateBuilder<CallReplacement>();
        for (var index = 1; index < lines.Length; index++)
        {
            // The text ends with a line break, so its last line is empty.
            if (lines[index].Length == 0 && index == lines.Length - 1)
                break;
            replacements.Add(Parse(lines[index].Split(CallReplacementListFormat.Separator)) ??
                throw Invalid(name, index + 1, "is not a call replacement"));
        }
        return replacements.ToImmutable();
    }

    private static CallReplacement? Parse(string[] fields) =>
        fields.Length == CallReplacementListFormat.FieldCount &&
        ParseMethod(fields.AsSpan(0, 3)) is { } caller &&
        ParseNumber(fields[3]) is { } offset &&
        ParseMethod(fields.AsSpan(4, 3)) is { } target
            ? new(caller, offset, target)
            : null;

    private static CallReplacementMethod? ParseMethod(ReadOnlySpan<string> fields) =>
        fields[0].Length != 0 && Guid.TryParseExact(fields[1], "D", out var version) && ParseNumber(fields[2]) is { } token
            ? new(fields[0], version, token)
            : null;

    private static int? ParseNumber(string text) =>
        int.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var number) && number >= 0
            ? number
            : null;

    private static CompilerException Invalid(string name, int line, string problem) => new(new CompilerDiagnostic(
        DiagnosticCode.InvalidCallReplacement, $"call replacement list '{name}': line {line} {problem}"));
}
