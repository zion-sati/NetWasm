// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Expansion;

public sealed class InlinedBodyBuilderTests
{
    private readonly InlinedBodyBuilder _builder = new(
        new BranchTargetRemapper(new InstructionOffsetResolver()), new ExceptionRegionRemapper(new InstructionOffsetResolver()));

    // The caller's `br 1; ret` around an inlined branch: the caller's target moves, the inlined one is already mapped.
    [Fact]
    public void InstructionsAreRenumberedAndTheCallersBranchesMoved()
    {
        var region = new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 1, 1, 1, null, null);
        var body = Body([Integer], [I(0, CilOperation.Branch, Target(1)), I(1, CilOperation.Return)]) with { ExceptionRegions = [region] };
        var output = new InliningOutput(body);
        output.Locals.Add(Point.StackKind);
        output.LocalTypes.Add(Point);
        output.Pinned.Add(1);
        var inlined = new CilExceptionRegion(CilExceptionRegionKind.Finally, 1, 1, 2, 1, null, null);
        var around = inlined with { TryOffset = 0, TryLength = 2 };
        output.Regions.Add(inlined);
        output.Regions.Add(around);
        output.Offsets.Add(0, 0);
        output.Keep(body.Instructions[0]);
        output.Add(ExpansionShapes.Made(CilOperation.Branch, Target(1)));
        output.Offsets.Add(1, 2);
        output.Keep(body.Instructions[1]);

        var built = _builder.Build(body, output);

        Assert.Equal(
            [
                I(0, CilOperation.Branch, Target(2)) with { OriginalOffset = 0 },
                I(1, CilOperation.Branch, Target(1)) with { OriginalOffset = 70 },
                I(2, CilOperation.Return) with { OriginalOffset = 1 },
            ],
            built.Instructions);
        Assert.Equal([Integer, Point], built.LocalSignatureTypes);
        Assert.Equal([CliValueKind.I4, CliValueKind.ValueType], built.Locals);
        Assert.Equal([1], built.PinnedLocals);
        // An inlined callee's regions keep their order, the inner one first, and come before the caller's. They are at their final
        // offsets already.
        Assert.Equal([inlined, around, region with { TryLength = 2, HandlerOffset = 2 }], built.ExceptionRegions);
        Assert.Throws<ArgumentNullException>(() => _builder.Build(null!, output));
        Assert.Throws<ArgumentNullException>(() => _builder.Build(body, null!));
    }
}
