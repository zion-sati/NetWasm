// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed partial class SourceMethodNamer : ISourceMethodNamer
{
    private static readonly char[] Nesting = ['+', '/'];
    private static readonly string[] Accessors = ["get_", "set_", "add_", "remove_"];

    public string Name(string type, string method)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(method);
        var full = Assembly().Replace(type, "");
        // The types the C# compiler makes for a method's code are nested in the one the source has.
        var made = GeneratedType().Match(full);
        var source = Arity().Replace(made.Success ? full[..made.Index] : full, "").Replace('+', '.').Replace('/', '.');
        var names = made.Success ? full[(made.Index + 1)..].Split(Nesting) : [];
        var name = names.Append(method).Where(IsGenerated).Select(Written).LastOrDefault(static written => written.Length != 0) ?? (made.Success ? "" : Member(method));
        return name.Length == 0 ? source : $"{source}.{name}";
    }

    private static bool IsGenerated(string name) => name.StartsWith('<');

    // <Run>b__0_1, <Run>d__2 and <<Run>b__0>d are of Run; <>c is of no method.
    private static string Written(string generated)
    {
        var name = generated.TrimStart('<');
        return name.IndexOf('>') is > 0 and var end ? name[..end] : "";
    }

    // A constructor goes by its type's name.
    private static string Member(string name) => name.StartsWith('.') ? ""
        : Accessors.FirstOrDefault(accessor => name.StartsWith(accessor, StringComparison.Ordinal)) is { } accessor ? name[accessor.Length..] : name;

    [GeneratedRegex(@"\[[^\]]*\]", RegexOptions.CultureInvariant)]
    private static partial Regex Assembly();

    [GeneratedRegex("[+/](?=<)", RegexOptions.CultureInvariant)]
    private static partial Regex GeneratedType();

    [GeneratedRegex("`[0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex Arity();
}
