// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.CompositeFormats.ConstantFormats.FormatFixtures;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats.ConstantFormats;

public sealed class CompositeFormatArgumentLocatorTests
{
    private readonly CompositeFormatArgumentLocator _locator = new();

    [Fact]
    public void EachArgumentIsReadByTheCall()
    {
        var scan = Scan([3], Text("{0}{1}", 0), Null(1), Null(2), Op(CilOperation.Call, 3),
            Op(CilOperation.Pop, 1), Op(CilOperation.Return, 0));

        var sources = _locator.Locate(scan, 3, new(2, false))!;

        Assert.Equal(0, sources.FormatSlot);
        Assert.Equal([new(3, 1, 3), new(3, 2, 3)], sources.Arguments.ToArray());
        Assert.Empty(sources.Removed);
        Assert.Null(_locator.Locate(scan, 3, new(3, false)));
        Assert.Null(_locator.Locate(
            scan with { Validated = scan.Validated with { InstructionEntryStacks = scan.Validated.InstructionEntryStacks.Remove(3) } },
            3, new(2, false)));
    }

    [Fact]
    public void AParamsArgumentIsReadByItsStore()
    {
        var sources = Locate([Int(2, 1), Array(Element, 2), .. Stored(0), .. Stored(1)])!;

        Assert.Equal(0, sources.FormatSlot);
        Assert.Equal([new(6, 4, 6), new(10, 4, 10)], sources.Arguments.ToArray());
        Assert.Equal([3, 4, 6, 7, 8, 10, 1, 2], sources.Removed.ToArray());
    }

    [Fact]
    public void AnyOtherParamsArrayIsLeftAlone()
    {
        // No format below the array.
        Assert.Null(_locator.Locate(Scan([1], Null(0), Op(CilOperation.Call, 1), Op(CilOperation.Return, 1)), 1, Params));
        Assert.Null(Locate([Null(1), Null(2)]));
        Assert.Null(Locate([Int(2, 1), Array(CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, false), 2),
            .. Stored(0), .. Stored(1)]));
        Assert.Null(Locate([Null(1), Array(Element, 2), .. Stored(0)]));
        Assert.Null(Locate([Int(3, 1), Array(Element, 2), .. Stored(0), .. Stored(1)]));
        Assert.Null(Locate([Int(0, 1), Array(Element, 2)]));
        Assert.Null(Locate([Int(9, 1), Array(Element, 2), .. Enumerable.Range(0, 9).SelectMany(Stored)]));
        // An index that is not the element's, or no constant at all.
        Assert.Null(Locate([Int(1, 1), Array(Element, 2), .. Stored(5)]));
        Assert.Null(Locate([Int(1, 1), Array(Element, 2), Op(CilOperation.Duplicate, 2), Null(3), Null(4),
            Op(CilOperation.StoreArrayElementReference, 5)]));
        // A copy of the array read by something other than its element's store.
        Assert.Null(Locate([Int(1, 1), Array(Element, 2), Op(CilOperation.Duplicate, 2), Op(CilOperation.Pop, 3)]));
    }

    [Fact]
    public void AnArrayCopyAThrowAlsoReadsIsLeftAlone()
    {
        // The element's value is `x ? throw null : null`, so the throw reads the array's copies too.
        var scan = Scan([10], Text("{0}", 0), Int(1, 1), Array(Element, 2), Op(CilOperation.Duplicate, 2), Int(0, 3),
            (CilOperation.LoadArgument, new CilOperand.Index(0), 4), Jump(CilOperation.BranchIfFalse, 8, 5),
            Op(CilOperation.Throw, 4), Null(4), Op(CilOperation.StoreArrayElementReference, 5), Op(CilOperation.Call, 2),
            Op(CilOperation.Pop, 1), Op(CilOperation.Return, 0));

        Assert.Null(_locator.Locate(scan, 10, Params));
    }

    private static CompositeFormatCall Params => new(1, false, Params: true);

    // dup, the element's index, its value and stelem.ref, on a stack of the format and the array.
    private static IEnumerable<(CilOperation, CilOperand, int)> Stored(int element) =>
        [Op(CilOperation.Duplicate, 2), Int(element, 3), Null(4), Op(CilOperation.StoreArrayElementReference, 5)];

    // The format, then what builds the array, the call taking both.
    private CompositeFormatSources? Locate((CilOperation, CilOperand, int)[] array)
    {
        (CilOperation, CilOperand, int)[] code =
            [Text("{0}", 0), .. array, Op(CilOperation.Call, 2), Op(CilOperation.Pop, 1), Op(CilOperation.Return, 0)];
        var call = array.Length + 1;
        return _locator.Locate(Scan([call], code), call, Params);
    }
}
