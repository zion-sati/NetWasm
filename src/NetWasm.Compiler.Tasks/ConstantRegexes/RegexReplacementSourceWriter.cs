// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

// A constructor's replacement gives a new object each time, as new does: a plain Regex that shares only the declaration's code
// and group names. A static method's uses the declaration's one object, as Regex's static methods keep the regexes they build.
internal sealed class RegexReplacementSourceWriter(IGeneratedRegexMethodNamer names) : IRegexReplacementSourceWriter
{
    private readonly IGeneratedRegexMethodNamer _names = names ?? throw new ArgumentNullException(nameof(names));

    public string Write(RegexMember member, RegexDeclaration declaration)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(declaration);
        var pattern = _names.Name(declaration);
        var parameters = string.Join(", ", member.Parameters.Select((type, index) => $"{type} a{index}"));
        var constants = $"a{member.PatternIndex}, {(member.OptionsIndex < 0 ? "RegexOptions.None" : $"a{member.OptionsIndex}")}" +
            (declaration.HasTimeout ? $", a{member.TimeoutIndex}" : "");
        var (returns, body) = member.Constructs
            ? ("Regex", $"Instances.Create(Patterns.{pattern}(), {constants})")
            : (member.ReturnType, $"Patterns.{pattern}({(declaration.HasTimeout ? constants : "")}).{member.Name}({Arguments(member)})");
        return $"        public static {returns} {_names.Name(member, declaration)}({parameters}) =>\n            {body};\n";
    }

    // The arguments that are not the regex's own: the input, and a replacement.
    private static string Arguments(RegexMember member) => string.Join(", ", Enumerable.Range(0, member.Parameters.Length)
        .Where(index => index != member.PatternIndex && index != member.OptionsIndex && index != member.TimeoutIndex)
        .Select(index => $"a{index}"));
}
