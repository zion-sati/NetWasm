// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Tests.Units;

// What a kept compile holds beside its module is read back as it was written.
public sealed class KeptCompilationFactsTests
{
    // The facts keep the result's sidecars, which a compile served from them writes again.
    [Fact]
    public void TheFactsKeepTheResultsSidecars()
    {
        var result = new ModuleCompilationResult([0x00, 0x61, 0x73, 0x6D], null!, 64);

        Assert.Null(KeptCompilationFacts.Of("options", result).TypeSymbols);
        var facts = KeptCompilationFacts.Of("options", result with
        {
            TypeSymbols = new(NetWasm.Compiler.Symbols.SymbolSidecarKind.Type, [1, 2]),
            MethodSymbols = new(NetWasm.Compiler.Symbols.SymbolSidecarKind.Method, [3]),
        });
        Assert.Equal("options", facts.Options);
        Assert.Equal([1, 2], facts.TypeSymbols);
        Assert.Equal([3], facts.MethodSymbols);
        var read = KeptCompilationFacts.Read(KeptCompilationFacts.Write(facts))!;
        Assert.Equal([1, 2], read.TypeSymbols);
        Assert.Equal([3], read.MethodSymbols);
        Assert.Equal(64, KeptCompilationFacts.Of("options", result).StaticDataEnd);
    }

    [Fact]
    public void NoFactsAreReadFromNothingOrFromAnotherShape()
    {
        Assert.Null(KeptCompilationFacts.Read([]));
        Assert.Null(KeptCompilationFacts.Read("{\"options\":"u8));
    }
}
