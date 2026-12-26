// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal sealed class RegexDeclarationValidator : IRegexDeclarationValidator
{
    // The options code can be generated for. NonBacktracking has another engine. An option newer than the build's .NET would be
    // accepted by one SDK and rejected by the next, so a program's output would depend on the machine that builds it.
    private const RegexOptions Generated = RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.ExplicitCapture |
        RegexOptions.Singleline | RegexOptions.IgnorePatternWhitespace | RegexOptions.RightToLeft | RegexOptions.ECMAScript |
        RegexOptions.CultureInvariant;

    public bool Accepts(RegexDeclaration declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        // A lone surrogate cannot pass through a source file, which is UTF-8.
        if ((declaration.Options & ~Generated) != 0 || !IsWellFormed(declaration.Pattern))
            return false;
        try
        {
            _ = new Regex(declaration.Pattern, declaration.Options);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool IsWellFormed(string text)
    {
        for (var index = 0; index < text.Length; index++)
        {
            if (!char.IsSurrogate(text[index]))
                continue;
            if (index + 1 == text.Length || !char.IsSurrogatePair(text[index], text[index + 1]))
                return false;
            index++;
        }
        return true;
    }
}
