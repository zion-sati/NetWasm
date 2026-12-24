// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// Where each stack slot came from after one instruction: a local plus a constant, an array's length, a constant, a sum
// of locals, or unknown.
public sealed class ValueOriginTrackerTests
{
    private const int Local = 1, Other = 2, Third = 3;

    private readonly ValueOriginTracker _tracker = new();
    private readonly List<ValueOrigin> _origins = [];
    private readonly Dictionary<int, ValueOrigin> _copies = [];

    [Fact]
    public void ALocalIsItsOwnOriginUntilItHoldsACopy()
    {
        Load(Local);
        Assert.Equal(ValueOrigin.FromLocal(Local), Assert.Single(_origins));

        Constant(4);
        Run(CilOperation.Add);
        Run(CilOperation.StoreLocal, Other);
        Assert.Empty(_origins);
        Load(Other);
        Assert.Equal(new ValueOrigin(Local, 4, false), Assert.Single(_origins));
    }

    [Fact]
    public void AddingOrSubtractingAConstantMovesTheOffset()
    {
        Load(Local);
        Constant(7);
        Run(CilOperation.Add);
        Constant(2);
        Run(CilOperation.Subtract);
        Assert.Equal(new ValueOrigin(Local, 5, false), Assert.Single(_origins));

        Constant(int.MaxValue);
        Run(CilOperation.Add);
        Assert.Equal(ValueOrigin.Unknown, Assert.Single(_origins));
    }

    [Fact]
    public void ALocalsArrayLengthKeepsItsOriginThroughNarrowing()
    {
        Load(Local);
        Run(CilOperation.LoadArrayLength);
        Run(CilOperation.ConvertInt32);
        Assert.Equal(new ValueOrigin(Local, 0, false, Length: true), Assert.Single(_origins));

        // The length of anything but a plain local is unknown, and so is a length another conversion changes.
        Run(CilOperation.ConvertInt64);
        Run(CilOperation.LoadArrayLength);
        Assert.Equal(ValueOrigin.Unknown, Assert.Single(_origins));
        Run(CilOperation.ConvertInt32);
        Assert.Equal(ValueOrigin.Unknown, Assert.Single(_origins));
    }

    [Fact]
    public void ALengthIsNoCopy()
    {
        Load(Local);
        Run(CilOperation.LoadArrayLength);
        Run(CilOperation.StoreLocal, Other);
        Constant(1);
        Run(CilOperation.StoreLocal, Third);
        Assert.Empty(_copies);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ThreeLocalsSum(bool added)
    {
        Load(Local);
        Load(Other);
        Run(CilOperation.Add);
        Load(Third);
        Run(added ? CilOperation.Add : CilOperation.Subtract);
        Assert.Equal(new ValueOrigin(Local, 0, false, Base: Other, Term: Third, TermNegated: !added), Assert.Single(_origins));
    }

    // Storing a local forgets every origin that names it: on the stack, and in the copies made from it.
    [Theory]
    [InlineData(Local)]
    [InlineData(Other)]
    [InlineData(Third)]
    public void AStoreForgetsTheOriginsThatNameTheLocal(int stored)
    {
        Load(Local);
        Load(Other);
        Run(CilOperation.Add);
        Load(Third);
        Run(CilOperation.Add);
        Run(CilOperation.Duplicate);
        Run(CilOperation.StoreLocal, 9);
        Assert.True(_copies.ContainsKey(9));

        Constant(0);
        Run(CilOperation.StoreLocal, stored);

        Assert.Equal(ValueOrigin.Unknown, Assert.Single(_origins));
        Assert.Empty(_copies);
    }

    [Theory]
    [InlineData(CilOperation.Nop, 0, 0)]
    [InlineData(CilOperation.Readonly, 0, 0)]
    [InlineData(CilOperation.Volatile, 0, 0)]
    [InlineData(CilOperation.Unaligned, 0, 0)]
    [InlineData(CilOperation.Negate, 1, 1)]
    [InlineData(CilOperation.OnesComplement, 1, 1)]
    [InlineData(CilOperation.LoadArrayElement, 2, 1)]
    [InlineData(CilOperation.LoadArrayElementReference, 2, 1)]
    [InlineData(CilOperation.LoadArrayElementAddress, 2, 1)]
    [InlineData(CilOperation.Multiply, 2, 1)]
    [InlineData(CilOperation.CompareEqual, 2, 1)]
    [InlineData(CilOperation.CompareLessThanUnsigned, 2, 1)]
    [InlineData(CilOperation.StoreArrayElement, 3, 0)]
    [InlineData(CilOperation.StoreArrayElementReference, 3, 0)]
    [InlineData(CilOperation.LoadField, 1, 1)]
    [InlineData(CilOperation.LoadFieldAddress, 1, 1)]
    [InlineData(CilOperation.LoadObject, 1, 1)]
    [InlineData(CilOperation.ConvertInt64, 1, 1)]
    [InlineData(CilOperation.Pop, 1, 0)]
    [InlineData(CilOperation.StoreArgument, 1, 0)]
    [InlineData(CilOperation.StoreStaticField, 1, 0)]
    [InlineData(CilOperation.StoreField, 2, 0)]
    [InlineData(CilOperation.StoreObject, 2, 0)]
    [InlineData(CilOperation.LoadInt64, 0, 1)]
    [InlineData(CilOperation.LoadArgument, 0, 1)]
    [InlineData(CilOperation.LoadLocalAddress, 0, 1)]
    [InlineData(CilOperation.LoadArgumentAddress, 0, 1)]
    [InlineData(CilOperation.LoadStaticField, 0, 1)]
    [InlineData(CilOperation.LoadStaticFieldAddress, 0, 1)]
    [InlineData(CilOperation.SizeOf, 0, 1)]
    public void EveryOtherInstructionLeavesUnknownValues(CilOperation operation, int consumed, int produced)
    {
        Constant(1);
        Load(Local);
        Constant(2);
        Load(Other);
        var below = _origins.Take(4 - consumed).ToArray();

        Run(operation);

        Assert.Equal([.. below, .. Enumerable.Repeat(ValueOrigin.Unknown, produced)], _origins);
    }

    [Fact]
    public void ACallLosesEveryOrigin()
    {
        Load(Local);
        Constant(1);
        Run(CilOperation.Add);
        Run(CilOperation.StoreLocal, Other);
        Load(Other);

        Run(CilOperation.Call);

        Assert.Empty(_origins);
        Assert.Empty(_copies);
    }

    private void Load(int local) => Run(CilOperation.LoadLocal, local);

    private void Constant(int value) =>
        _tracker.Track(new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(value)), _origins, _copies);

    private void Run(CilOperation operation, int? local = null) => _tracker.Track(
        new(0, 1, operation, local is { } index ? new CilOperand.Index(index) : new CilOperand.None()), _origins, _copies);
}
