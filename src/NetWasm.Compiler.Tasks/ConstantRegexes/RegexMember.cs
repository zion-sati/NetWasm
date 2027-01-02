// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

// A constructor of Regex or one of its static methods, its types written as C# names them.
internal sealed record RegexMember(string Name, ImmutableArray<string> Parameters, string ReturnType)
{
    public const string Constructor = ".ctor";
    public const string Options = "global::System.Text.RegularExpressions.RegexOptions";
    public const string Timeout = "global::System.TimeSpan";

    public bool Constructs => Name == Constructor;

    public int PatternIndex => Constructs ? 0 : 1;

    public int OptionsIndex => Parameters.IndexOf(Options);

    public int TimeoutIndex => Parameters.IndexOf(Timeout);
}
