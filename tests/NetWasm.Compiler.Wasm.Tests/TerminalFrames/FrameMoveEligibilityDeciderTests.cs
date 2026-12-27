// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.TerminalFrames.TerminalFrameFixture;

namespace NetWasm.Compiler.Wasm.Tests.TerminalFrames;

public sealed class FrameMoveEligibilityDeciderTests
{
    private readonly FrameMoveEligibilityDecider _decider = new(CreateArgumentSignatureTypes(new FakeProgram()));

    private static StructuredMethod Two(CliTypeIdentity? local = null) => Method(Sequence(Code(1), Code(2)),
        local is null ? [] : [local], Block(1, Flow(2)), Block(2, Return()));

    private static StructuredMethod Taking(CliTypeIdentity argument)
    {
        var method = Two();
        return method with
        {
            Header = method.Header with
            {
                Method = method.Header.Method with { Signature = new(CliTypeIdentity.FromStackKind(CliValueKind.Void), [argument]) },
            },
        };
    }

    [Theory]
    [InlineData(16, 0, true, true)]
    [InlineData(0, 1, true, true)]
    [InlineData(0, 1, false, true)]
    [InlineData(0, 0, true, false)]
    [InlineData(16, 1, false, false)]
    public void MovesOnlyWhatIsThereAndWithoutTailCopiesOnlyARootFrame(int size, int slots, bool copyTails, bool expected) =>
        Assert.Equal(expected, _decider.Decide(Two(), Layout(size), Roots(slots), copyTails));

    [Fact]
    public void KeepsTheFramesOfAMethodWithHandlersOrOneRegion()
    {
        var group = new StructuredExceptionGroup(new(0), null, 0, 1, [], [], [], null, null);
        var handled = Two() with { ExceptionGroups = ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty.Add(group.Id, group) };
        var single = Method(Sequence(Code(1)), Block(1, Return()));

        Assert.False(_decider.Decide(handled, Layout(), Roots(), true));
        Assert.False(_decider.Decide(single, Layout(), Roots(), true));
    }

    [Fact]
    public void KeepsTheFramesOfStorageThatIsNotTheMethodsOwn()
    {
        var one = ImmutableDictionary<int, int>.Empty.Add(0, 0);
        var native = Layout() with
        {
            NativeArgumentOffsets = ImmutableDictionary<(int InstructionOffset, int ParameterIndex), int>.Empty.Add((0, 0), 0),
        };

        Assert.False(_decider.Decide(Two(), native, Roots(), true));
        Assert.False(_decider.Decide(Two(), Layout() with { MemberScratchOffsets = one }, Roots(), true));
        Assert.False(_decider.Decide(Two(), Layout() with
        {
            MemberResultOffsets = ImmutableDictionary<CliTypeIdentity, int>.Empty.Add(CliTypeIdentity.FromStackKind(CliValueKind.ValueType), 0),
        }, Roots(), true));
        Assert.False(_decider.Decide(Two(), Layout() with { CallReceiverOffsets = one }, Roots(), true));
    }

    [Fact]
    public void KeepsTheFrameOfAValueTypeArgumentsCopy()
    {
        var pair = CliTypeIdentity.Named(Assembly, "Test", "Pair", isValueType: true);
        var framed = Layout(arguments: new() { [0] = 0 });

        Assert.False(_decider.Decide(Taking(pair), framed, Roots(), true));
        Assert.True(_decider.Decide(Taking(CliTypeIdentity.FromStackKind(CliValueKind.I4)), framed, Roots(), true));
    }

    [Theory]
    [InlineData(CliValueKind.I4, true)]
    [InlineData(CliValueKind.I8, true)]
    [InlineData(CliValueKind.F4, true)]
    [InlineData(CliValueKind.F8, true)]
    [InlineData(CliValueKind.NativeInt, true)]
    [InlineData(CliValueKind.ManagedReference, false)]
    [InlineData(CliValueKind.ValueType, false)]
    public void KeepsOnlyNumberScalarsInRegisters(CliValueKind kind, bool expected)
    {
        var method = Two(CliTypeIdentity.FromStackKind(kind));

        Assert.Equal(expected, _decider.Decide(method, Layout(scalars: [0], locals: new() { [0] = 0 }), Roots(), true));
    }

    [Theory]
    [InlineData("i1")]
    [InlineData("u1")]
    [InlineData("i2")]
    [InlineData("u2")]
    [InlineData("bool")]
    [InlineData("char")]
    public void KeepsNoNarrowScalarInARegister(string primitive)
    {
        var method = Two(CliTypeIdentity.Primitive(primitive, CliValueKind.I4));

        Assert.False(_decider.Decide(method, Layout(scalars: [0], locals: new() { [0] = 0 }), Roots(), true));
    }

    [Fact]
    public void AScalarWithoutAFrameSlotKeepsTheFrame() =>
        Assert.False(_decider.Decide(Two(CliTypeIdentity.FromStackKind(CliValueKind.I4)), Layout(scalars: [0]), Roots(), true));

    [Fact]
    public void RejectsAMissingResolver() =>
        Assert.Throws<ArgumentNullException>(() => new FrameMoveEligibilityDecider(null!));
}
