// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests.Planning;

public sealed class MovedLineNamerTests
{
    private readonly List<string?> _names = [null, "M", "M in a.cs:line 3", "M in a.cs:line 4"];

    // The method's own symbol stands for code without a line.
    private static EditedMethodSymbols Held => new(1, [new(0, 2), new(2, 1), new(4, 3)], [], []);

    private SymbolNameList Names => new(_names);

    [Fact]
    public void ALineThatOnlyMovedRenamesItsSymbol()
    {
        Assert.True(new MovedLineNamer().TryName(Held, [new(0, "a.cs", 8), new(2, null, 0), new(4, "a.cs", 9)], Names));

        Assert.Equal([null, "M", "M in a.cs:line 8", "M in a.cs:line 9"], _names);
    }

    // Its code changed: another count, another offset, or a line where there was none.
    [Theory]
    [InlineData(new[] { 0, 2 }, new[] { 3, 0 })]
    [InlineData(new[] { 0, 3, 4 }, new[] { 3, 0, 4 })]
    [InlineData(new[] { 0, 2, 4 }, new[] { 3, 5, 4 })]
    [InlineData(new[] { 0, 2, 4 }, new[] { 0, 0, 4 })]
    public void CodeThatChangedNamesNothing(int[] offsets, int[] lines)
    {
        WasmSourceLocation[] now = [.. offsets.Zip(lines, static (offset, line) => new WasmSourceLocation(offset, line == 0 ? null : "a.cs", line))];

        Assert.False(new MovedLineNamer().TryName(Held, [.. now], Names));

        Assert.Equal([null, "M", "M in a.cs:line 3", "M in a.cs:line 4"], _names);
    }

    // The code reports no line, or the sources no longer have the method, whose names stay for the code that still runs.
    [Fact]
    public void WithoutLinesOnEitherSideTheNamesStay()
    {
        Assert.True(new MovedLineNamer().TryName(new(1, [], [], []), [new(0, "a.cs", 8)], Names));
        Assert.True(new MovedLineNamer().TryName(Held, [], Names));

        Assert.Equal([null, "M", "M in a.cs:line 3", "M in a.cs:line 4"], _names);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("symbols", () => new MovedLineNamer().TryName(null!, [], Names));
        Assert.Throws<ArgumentNullException>("names", () => new MovedLineNamer().TryName(Held, [], null!));
    }
}
