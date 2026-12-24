// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;
using static NetWasm.Compiler.Wasm.Tests.StructLanes.StructLaneFixtures;

namespace NetWasm.Compiler.Wasm.Tests.StructLanes;

public sealed class FilterCaptureFinderTests
{
    [Fact]
    public void AFilterCapturesWhatItsBodyNamesAndItsRoots()
    {
        CilInstruction[] body =
        [
            Arg(0, CilOperation.LoadArgument, 1), Arg(1, CilOperation.StoreArgument, 2), Arg(2, CilOperation.LoadArgumentAddress, 3),
            Load(3, 4), Store(4, 5), Address(5, 6), Value(6),
        ];
        var point = new SafepointRootMap(6,
            [new(RootSourceKind.Argument, 7), new(RootSourceKind.Local, 8), new(RootSourceKind.EvaluationStack, 11)],
            [new(RootSourceKind.ManagedAddressArgument, 9), new(RootSourceKind.ManagedAddressLocal, 10)]);

        var captured = Finder(body).Find(Filtered(CilExceptionRegionKind.Filter), Roots((6, point)));

        Assert.Equal(
        [
            new(true, 1), new(true, 2), new(true, 3), new(true, 7), new(true, 9),
            new(false, 4), new(false, 5), new(false, 6), new(false, 8), new(false, 10),
        ], captured!.OrderBy(static slot => slot.IsArgument ? 0 : 1).ThenBy(static slot => slot.Index));
    }

    [Fact]
    public void AMethodWithoutAFilterCapturesNothing()
    {
        Assert.Null(Finder(Load(0)).Find(Filtered(CilExceptionRegionKind.Catch), Roots()));
        Assert.Null(Finder(Load(0)).Find(Filtered(CilExceptionRegionKind.Filter, hasBlock: false), Roots()));
        Assert.Empty(Finder().Find(Filtered(CilExceptionRegionKind.Filter), Roots())!);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new FilterCaptureFinder(null!, new Body([])));
        Assert.Throws<ArgumentNullException>(() => new FilterCaptureFinder(ExceptionGroupShapes.Enumerator(), null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!, Roots()));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(Filtered(CilExceptionRegionKind.Filter), null!));
    }

    private static FilterCaptureFinder Finder(params CilInstruction[] body) => new(new Groups(), new Body(body));

    private static StructuredMethod Filtered(CilExceptionRegionKind kind, bool hasBlock = true)
    {
        var method = WithGroup(Method([Pair], Block(0, Return(0))), kind);
        if (!hasBlock) return method;
        var group = method.ExceptionGroups[new(0)];
        return method with
        {
            ExceptionGroups = method.ExceptionGroups.SetItem(group.Id,
                group with { Clauses = [group.Clauses[0] with { FilterBlock = new StructuredBlockId(0) }] }),
        };
    }

    private sealed class Groups : IExceptionGroupEnumerator
    {
        public IEnumerable<StructuredExceptionGroupId> Enumerate(StructuredMethod method) => [new(0)];
    }

    private sealed class Body(CilInstruction[] instructions) : IFilterBodyReader
    {
        public IEnumerable<CilInstruction> Read(StructuredMethod method, StructuredSequence? body) => instructions;
    }
}
