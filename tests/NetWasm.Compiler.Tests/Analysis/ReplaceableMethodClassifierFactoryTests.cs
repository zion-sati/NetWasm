// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class ReplaceableMethodClassifierFactoryTests
{
    [Fact]
    public void OnlyNamedAssembliesMakeMethodsReplaceable()
    {
        Assert.IsType<NoReplaceableMethods>(ReplaceableMethodClassifierFactory.Create(null));
        Assert.IsType<NoReplaceableMethods>(ReplaceableMethodClassifierFactory.Create(PatchableAssemblies.None));
        Assert.IsType<AssemblyMethodClassifier>(ReplaceableMethodClassifierFactory.Create(new(["App"])));
    }
}
