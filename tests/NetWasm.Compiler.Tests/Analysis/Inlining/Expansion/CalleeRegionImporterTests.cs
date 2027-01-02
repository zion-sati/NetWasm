// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Expansion;

public sealed class CalleeRegionImporterTests
{
    private static readonly Dictionary<int, int> Offsets = new() { [0] = 10, [2] = 15, [4] = 19, [6] = 21 };
    private readonly CalleeRegionImporter _importer = new(new ExceptionRegionRemapper(new InstructionOffsetResolver()));

    // In order, at the callee's offsets in the caller; a local one names is now the caller's.
    [Fact]
    public void TheRegionsMoveWithTheCode()
    {
        var output = ExpansionShapes.Output();
        var inner = new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 2, 2, 2, null, null);
        var outer = new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 4, 4, 2, null, null) { PassThroughLocal = 1 };

        _importer.Import([inner, outer], new(3, 5), Offsets, output);

        Assert.Equal(
            [
                inner with { TryOffset = 10, TryLength = 5, HandlerOffset = 15, HandlerLength = 4 },
                outer with { TryOffset = 10, TryLength = 9, HandlerOffset = 19, HandlerLength = 2, PassThroughLocal = 6 },
            ],
            output.Regions);
    }

    [Fact]
    public void ItNeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>(() => _importer.Import([], new(0, 0), null!, ExpansionShapes.Output()));
        Assert.Throws<ArgumentNullException>(() => _importer.Import([], new(0, 0), Offsets, null!));
    }
}
