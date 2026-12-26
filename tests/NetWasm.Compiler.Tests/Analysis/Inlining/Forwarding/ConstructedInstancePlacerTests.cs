// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Inlining.Forwarding;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Forwarding;

public sealed class ConstructedInstancePlacerTests
{
    private static readonly CilMethodBody Construction = Body([Integer, Point],
        [I(0, CilOperation.NewObject, Constructor(Point, 0)), I(1, CilOperation.StoreLocal, Local(1)), I(2, CilOperation.Return)]);

    [Fact]
    public void AStoredValueIsBuiltInItsLocal()
    {
        var output = new InliningOutput(Construction);

        Assert.Equal(new ConstructedInstance(1, 1), new ConstructedInstancePlacer(new Destination(1)).Place(Caller(Producers(Construction)), 0, Point, output));
        Assert.Equal(2, output.Locals.Count);
    }

    [Fact]
    public void AnyOtherIsBuiltInAFreshLocal()
    {
        var output = new InliningOutput(Construction);

        Assert.Equal(new ConstructedInstance(2, null), new ConstructedInstancePlacer(new Destination(null)).Place(Caller(Producers(Construction)), 0, Point, output));
        Assert.Equal([CliValueKind.I4, CliValueKind.ValueType, CliValueKind.ValueType], output.Locals);
        Assert.Equal([Integer, Point, Point], output.LocalTypes);
    }

    [Fact]
    public void ItNeedsItsInputs()
    {
        var placer = new ConstructedInstancePlacer(new Destination(null));
        var caller = Caller(Producers(Construction));
        Assert.Throws<ArgumentNullException>(() => placer.Place(null!, 0, Point, new(Construction)));
        Assert.Throws<ArgumentNullException>(() => placer.Place(caller, 0, null!, new(Construction)));
        Assert.Throws<ArgumentNullException>(() => placer.Place(caller, 0, Point, null!));
    }

    private sealed class Destination(int? store) : IConstructionDestinationFinder
    {
        public int? Find(InliningCaller caller, int construction, CliTypeIdentity type) => store;
    }
}
