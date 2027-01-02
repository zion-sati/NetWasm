// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Inlining.Forwarding;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Forwarding;

public sealed class ConstructionDestinationFinderTests
{
    private readonly ConstructionDestinationFinder _finder = new();
    private static readonly CliValueKind[] Value = [CliValueKind.ValueType];

    // newobj; <between>; stloc 0; ret
    [Theory]
    [InlineData("nothing", 2)]
    [InlineData("a call", null)]
    [InlineData("a read of the local", null)]
    [InlineData("its address", null)]
    [InlineData("another type", null)]
    [InlineData("a try region", null)]
    [InlineData("entered", null)]
    [InlineData("stores something else", null)]
    public void TheStoreIsFoundPastPlainInstructionsThatLeaveTheLocalAlone(string between, int? store)
    {
        var middle = between switch
        {
            "a call" => I(1, CilOperation.Call),
            "a read of the local" => I(1, CilOperation.LoadLocal, Local(0)),
            "its address" => I(1, CilOperation.LoadLocalAddress, Local(0)),
            _ => I(1, CilOperation.Nop),
        };
        var body = Body([between == "another type" ? Other : Point, Integer],
        [
            I(0, CilOperation.NewObject, Constructor(Point, 0)), middle, I(2, CilOperation.StoreLocal, Local(0)),
            I(3, CilOperation.Branch, Target(between == "entered" ? 1 : 0)),
        ]);
        if (between == "a try region")
        {
            body = body with { ExceptionRegions = [new(CilExceptionRegionKind.Catch, 0, 1, 1, 1, null, null)] };
        }
        // Where something else is stored, another value is on top of the constructed one.
        var producers = between switch
        {
            "stores something else" => Producers(body, [], Value, [.. Value, CliValueKind.I4]),
            "a read of the local" => Producers(body, [], Value, [.. Value, CliValueKind.ValueType]),
            _ => Producers(body, [], Value, Value),
        };

        Assert.Equal(store, _finder.Find(Caller(producers), 0, Point));
    }

    // The value stays under one pushed after it, stored first: only a store of the constructed value itself answers,
    // and only when nothing read or stored its local in between.
    [Theory]
    [InlineData("LoadInt32", 1, 4)]
    [InlineData("LoadLocal", 0, null)]
    [InlineData("LoadLocal", 1, 4)]
    [InlineData("LoadArgument", 0, 4)]
    public void AValuePushedAboveItIsStoredFirst(string push, int index, int? store)
    {
        var operation = Enum.Parse<CilOperation>(push);
        var body = Body([Point, Integer],
        [
            I(0, CilOperation.NewObject, Constructor(Point, 0)),
            I(1, operation, operation == CilOperation.LoadInt32 ? new CilOperand.ConstantI4(1) : Local(index)),
            I(2, CilOperation.StoreLocal, Local(1)), I(3, CilOperation.Nop), I(4, CilOperation.StoreLocal, Local(0)),
            I(5, CilOperation.Return),
        ]);

        Assert.Equal(store, _finder.Find(Caller(Producers(body, [], Value, [.. Value, CliValueKind.I4], Value, Value, [])), 0, Point));
    }

    // The constructor may read the local through its address while it writes the new value (`p = new Point(ref p)`).
    [Theory]
    [InlineData(0, null)]
    [InlineData(1, 1)]
    public void ALocalSomethingMayReachByItsAddressIsNoDestination(int held, int? store)
    {
        var body = Body([Point, Point],
            [I(0, CilOperation.NewObject, Constructor(Point, 0)), I(1, CilOperation.StoreLocal, Local(0)), I(2, CilOperation.Return)]);
        var caller = Caller(Producers(body, [], Value, []), (false, 0)) with { HeldLocals = new(ImmutableHashSet.Create(held)) };

        Assert.Equal(store, _finder.Find(caller, 0, Point));
    }

    [Fact]
    public void AValueNeverStoredHasNone()
    {
        var producers = Producers(Body([Point], [I(0, CilOperation.NewObject, Constructor(Point, 0)), I(1, CilOperation.Pop)]), [], Value);
        Assert.Null(_finder.Find(Caller(producers), 0, Point));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(null!, 0, Point));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(Caller(producers), 0, null!));
    }
}
