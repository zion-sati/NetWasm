// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.ComponentModel.Optimization;

namespace NetWasm.Compiler.Analysis;

internal static class ReplaceableMethodClassifierFactory
{
    public static IReplaceableMethodClassifier Create(PatchableAssemblies? assemblies) =>
        assemblies is null || assemblies.Names.IsEmpty ? new NoReplaceableMethods() : new AssemblyMethodClassifier(assemblies.Names);
}
