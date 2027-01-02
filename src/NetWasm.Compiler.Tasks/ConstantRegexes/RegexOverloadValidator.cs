// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal sealed class RegexOverloadValidator : IRegexOverloadValidator
{
    private const string Text = "string";
    private const string Characters = "global::System.ReadOnlySpan<char>";
    private const string Evaluator = "global::System.Text.RegularExpressions.MatchEvaluator";

    // [input,] pattern [, replacement or evaluator] [, options] [, timeout]: an overload of any other shape stays as it is.
    public bool Accepts(RegexMember member)
    {
        ArgumentNullException.ThrowIfNull(member);
        var parameters = member.Parameters.AsSpan();
        if (!member.Constructs)
        {
            if (parameters is not ([Text, ..] or [Characters, ..]))
                return false;
            parameters = parameters[1..];
        }
        if (parameters is not [Text, ..])
            return false;
        parameters = parameters[1..];
        if (member.Name == "Replace")
        {
            if (parameters is not ([Text, ..] or [Evaluator, ..]))
                return false;
            parameters = parameters[1..];
        }
        return parameters is [] or [RegexMember.Options] or [RegexMember.Options, RegexMember.Timeout];
    }
}
