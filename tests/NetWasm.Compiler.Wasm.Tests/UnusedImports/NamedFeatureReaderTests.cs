// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission.UnusedImports;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.UnusedImports;

public sealed class NamedFeatureReaderTests
{
    private static readonly ImmutableArray<string?> Features = [null, "a", "b"];

    [Fact]
    public void NeedsAScanner() => Assert.Throws<ArgumentNullException>("scanner", () => new NamedFeatureReader(null!));

    // No locals; calls of the imports 2, 1, 2 and 0 and of the module's own first function, end.
    [Fact]
    public void EachFeatureABodyCallsIsNamedOnce() =>
        Assert.Equal(["b", "a"], Read([0x00, 0x10, 2, 0x10, 1, 0x10, 2, 0x10, 0, 0x10, 3, 0x0B]));

    // No locals; ref.func 1, drop, global.get 2, drop, end.
    [Fact]
    public void AFunctionTakenAsAValueCountsAndAGlobalOfThatNumberDoesNot() => Assert.Equal(["a"], Read([0x00, 0xD2, 1, 0x1A, 0x23, 2, 0x1A, 0x0B]));

    private static string[] Read(byte[] body) => [.. new NamedFeatureReader(new WasmIndexOperandScanner()).Read(body, Features)];
}
