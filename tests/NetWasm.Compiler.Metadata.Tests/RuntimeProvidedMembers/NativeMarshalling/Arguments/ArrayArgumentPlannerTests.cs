// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results;
using static NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling.SignatureTypes;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling.Arguments;

public sealed class ArrayArgumentPlannerTests
{
    private static NativeArgumentRequest Array(CliTypeIdentity element, UnmanagedType? subtype = null, UnmanagedType? marshalAs = null) =>
        Argument(CliTypeIdentity.SzArray(element), marshalAs: marshalAs) with { ArrayElement = subtype };

    [Fact]
    public void TheFirstPlannerThatKnowsTheElementsPlans()
    {
        var known = new NativeArgumentStreams([], [], [], [], []);
        var planner = new ArrayArgumentPlanner([new Answers(null), new Answers(known), new Answers(new([], [], [], [], []))]);

        Assert.Same(known, planner.Plan(Array(Int32Type)));
        Assert.Same(known, planner.Plan(Array(Int32Type, marshalAs: UnmanagedType.LPArray)));
        Assert.Null(planner.Plan(Argument(Int32Type)));
    }

    [Fact]
    public void AnArrayNoPlannerKnowsFailsTheBuild()
    {
        var planner = new ArrayArgumentPlanner([new Answers(null)]);

        Rejects("elements must be blittable", () => planner.Plan(Array(ObjectType)));
        Rejects("", () => planner.Plan(Array(Int32Type, marshalAs: UnmanagedType.SafeArray)));
        Rejects("must be a single-dimensional", () => planner.Plan(Argument(CliTypeIdentity.Array(Int32Type, 2))));
    }

    [Fact]
    public void Utf16CharactersAndBlittableElementsArePinned()
    {
        var utf16 = new Utf16ArrayArgumentPlanner(ConversionStubs.Members());
        var blittable = new BlittableArrayArgumentPlanner(new BlittableTypes(Int32Type), ConversionStubs.Members());

        Assert.Contains("GetArrayDataReference", Lines(utf16.Plan(Array(CharType, UnmanagedType.U2))));
        Assert.Null(utf16.Plan(Array(CharType, UnmanagedType.U1)));
        Assert.Contains("GetArrayDataReference", Lines(blittable.Plan(Array(Int32Type))));
        Assert.Null(blittable.Plan(Array(ObjectType)));
    }

    [Fact]
    public void ConvertingElementsPassAsACopy()
    {
        var planner = new ConvertedArrayArgumentPlanner(ConversionStubs.Arrays());

        Assert.Contains(Lines(planner.Plan(Array(BoolType))), line => line.StartsWith("ConvertArraySpaceToNative", StringComparison.Ordinal));
        Assert.True(planner.Plan(Array(BoolType))!.Unmarshal.IsEmpty);
        Assert.False(planner.Plan(Array(BoolType) with { Flow = NativeParameterFlow.Out })!.Unmarshal.IsEmpty);
        Assert.Null(planner.Plan(Array(Int32Type)));
        Rejects("", () => planner.Plan(Array(BoolType, UnmanagedType.LPStr)));
    }

    [Fact]
    public void StructsThatConvertPassAsACopy()
    {
        Assert.Contains("AllocateSpaceForUnmanagedElements",
            Lines(new StructArrayArgumentPlanner(new Copiers(new EmptyCopier()), ConversionStubs.Members()).Plan(Array(PairType))));
        Assert.Null(new StructArrayArgumentPlanner(new Copiers(null), ConversionStubs.Members()).Plan(Array(PairType)));
        Assert.Null(new StructArrayArgumentPlanner(new Copiers(new EmptyCopier()), ConversionStubs.Members()).Plan(Array(Int32Type)));
    }

    private sealed class Answers(NativeArgumentStreams? streams) : INativeArgumentPlanner
    {
        public NativeArgumentStreams? Plan(NativeArgumentRequest request) => streams;
    }

    private sealed class BlittableTypes(CliTypeIdentity blittable) : INativeBlittableTypeClassifier
    {
        public bool IsBlittable(CliTypeIdentity type) => type.Equals(blittable);
    }
}
