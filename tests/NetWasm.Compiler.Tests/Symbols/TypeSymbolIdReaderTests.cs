// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Tests.Symbols;

public sealed class TypeSymbolIdReaderTests
{
    [Fact]
    public void TheTypesOfAFileAreThoseItNames()
    {
        var file = new SymbolSidecarWriter().Write(SymbolSidecarKind.Type, new('a', 32),
            [new(700, ["Late", "Some", "Some.Late", "Some.Late"]), new(3, ["First", null, "First", "First"])]);

        Assert.Equal([3, 700], new TypeSymbolIdReader().Read(file.Bytes).Order());
        Assert.Empty(new TypeSymbolIdReader().Read(null));
    }
}
