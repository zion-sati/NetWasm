// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Outlines;

namespace NetWasm.FastEdits.Rewriting;

/// <summary>An output of the C# compiler, and what a later step of the build made of it, such as the one that compiles XAML.</summary>
/// <param name="Source">The outline of the C# compiler's output.</param>
/// <param name="IsUnchanged">No step did anything to it, as in a project without XAML.</param>
/// <param name="Rewritten">The methods to which the step gave another body.</param>
/// <param name="Tokens">The metadata tokens in the step's output, by name.</param>
internal sealed record RewrittenAssembly(
    AssemblyOutline Source,
    EmittedAssembly Result,
    bool IsUnchanged,
    FrozenSet<string> Rewritten,
    FrozenDictionary<string, int> Tokens);
