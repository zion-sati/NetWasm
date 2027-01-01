// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Symbols;
using Xunit;

namespace NetWasm.Compiler.Tests.Symbols;

public sealed class TypeSymbolSidecarExtenderTests
{
    private static readonly string Build = new('a', SymbolSidecarWriter.BuildIdLength);
    private static readonly SymbolSidecarEntry First = new(1, ["First", null, "Outer+First", "Outer+First"]), Last = new(100, ["App, Version=1.0.0.0", null, null, ""]);

    // As if the sidecar had been written with all of them.
    [Fact]
    public void TheNamesOfMoreTypesAreAmongTheOthers()
    {
        var extender = new TypeSymbolSidecarExtender(new TypeSymbolReader(), new SymbolSidecarWriter());

        var extended = extender.Extend(new SymbolSidecarWriter().Write(SymbolSidecarKind.Type, Build, [First, Last]).Bytes, [new(7, "Added", "Some", "Some.Added", "Some.Added"), new(8, "Bare", null, "Bare", "Bare")]);

        Assert.Equal(new SymbolSidecarWriter().Write(SymbolSidecarKind.Type, Build,
            [First, new(7, ["Added", "Some", "Some.Added", "Some.Added"]), new(8, ["Bare", null, "Bare", "Bare"]), Last]).Bytes, extended);
        Assert.Equal([1, 7, 8, 100], new TypeSymbolIdReader().Read(extended).Order());
        Assert.Equal(First.Strings, new TypeSymbolReader().Read(extended)[0].Strings);
        Assert.Throws<ArgumentNullException>("reader", () => new TypeSymbolSidecarExtender(null!, new SymbolSidecarWriter()));
        Assert.Throws<ArgumentNullException>("sidecars", () => new TypeSymbolSidecarExtender(new TypeSymbolReader(), null!));
        Assert.Throws<ArgumentNullException>("typeSymbols", () => new TypeSymbolReader().Read(null!));
        Assert.Throws<ArgumentNullException>("typeSymbols", () => extender.Extend(null!, []));
    }
}
