// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal sealed class RegexPatternSourceWriter(IGeneratedRegexMethodNamer names, ICSharpLiteralWriter literals) : IRegexPatternSourceWriter
{
    private readonly IGeneratedRegexMethodNamer _names = names ?? throw new ArgumentNullException(nameof(names));
    private readonly ICSharpLiteralWriter _literals = literals ?? throw new ArgumentNullException(nameof(literals));

    public string Write(RegexDeclaration declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        var name = _names.Name(declaration);
        // The timeout only makes the generator write code that checks one; the object carries the caller's.
        var text = $"        [GeneratedRegex({_literals.Write(declaration.Pattern)}, (RegexOptions){(int)declaration.Options}{(declaration.HasTimeout ? ", 1" : "")})]\n" +
            $"        internal static partial Regex {name}();\n";
        return !declaration.HasTimeout ? text : text +
            $"\n        private static Regex s_{name};\n\n" +
            $"        internal static Regex {name}(string pattern, RegexOptions options, TimeSpan matchTimeout) =>\n" +
            $"            s_{name} is {{ }} last && last.MatchTimeout == matchTimeout ? last : s_{name} = Instances.Create({name}(), pattern, options, matchTimeout);\n";
    }
}
