// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Merging;
using NetWasm.Compiler.ComponentModel.SimilarFunctions;
using static NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions.SimilarFunctionModules;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions;

public sealed class WasmSharedCopySelectorTests
{
    private const byte CallOpcode = 0x10, I32Const = 0x41;

    // Copy i calls function i at 4, in a loop of 100 bytes. The turn of 1,024 bytes is the first long one.
    [Fact]
    public void ACopyWhoseLoopCallsAShortFunctionOfItsOwnIsLeftOut()
    {
        var selected = Choose([new(4, 100)], Copies(0, 1, 2, 3), [924, 923, 5000, 1]);

        Assert.Equal([0, 2], selected.Copies.Select(copy => copy.Function));
        Assert.Equal(7u, selected.Type);
    }

    [Fact]
    public void AllMayBeLeftOut() =>
        Assert.Empty(Choose([new(4, 100)], Copies(0, 1), [1, 1]).Copies);

    // The host runs an imported function, which costs more than the call.
    [Fact]
    public void AnImportedFunctionIsNotShort() =>
        Assert.Equal([0, 2], Choose([new(4, 100)], Copies(0, 1, 2), [null, 1, null]).Copies.Select(copy => copy.Function));

    [Fact]
    public void AFunctionThatEveryCopyCallsIsStillCalledDirectly()
    {
        var copies = Copies(2, 2, 2);

        Assert.Same(copies, Choose([new(4, 100)], copies, [1, 1, 1]));
    }

    [Fact]
    public void ACallThatNoTurnHasToRunDoesNotCount()
    {
        var copies = Copies(0, 1, 2);

        Assert.Same(copies, Choose([new(40, 100)], copies, [1, 1, 1]));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new WasmSharedCopySelector(null!));
        var selector = new WasmSharedCopySelector(new LoopCalls([]));
        Assert.Throws<ArgumentNullException>(() => selector.Choose(null!, Copies(0), []));
        Assert.Throws<ArgumentNullException>(() => selector.Choose([], null!, []));
        Assert.Throws<ArgumentNullException>(() => selector.Choose([], Copies(0), null!));
    }

    private static WasmSimilarFunctions Choose(WasmLoopCall[] calls, WasmSimilarFunctions copies, int?[] lengths) =>
        new WasmSharedCopySelector(new LoopCalls(calls)).Choose([], copies, lengths);

    private static WasmSimilarFunctions Copies(params int[] callees) => new(7,
        [.. callees.Select((callee, copy) => new WasmFunctionCopy(copy, default, [new(1, 4, I32Const, 1000 + copy), new(4, 6, CallOpcode, callee)]))]);

    private sealed class LoopCalls(WasmLoopCall[] calls) : IWasmLoopCallReader
    {
        public IReadOnlyList<WasmLoopCall> Read(byte[] coreModule, WasmMergeRange body) => calls;
    }
}
