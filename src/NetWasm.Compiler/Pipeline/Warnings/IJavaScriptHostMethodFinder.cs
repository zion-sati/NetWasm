// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Warnings;

/// <summary>Finds the reached methods that need a JavaScript host, in the order of their names.</summary>
internal interface IJavaScriptHostMethodFinder
{
    ImmutableArray<string> Find(ReachableProgram program, ISymbolFormatter symbols);
}
