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

public sealed class PrimitiveArgumentPlannerTests
{
    private readonly PrimitiveArgumentPlanner _planner = new PrimitiveArgumentPlanner();

    [Fact]
    public void ANumberPassesAsItIs()
    {
        Assert.Equal(["call", "LoadArgument 0", "after", "finally"], Lines(_planner.Plan(Argument(Int32Type))));
        Assert.Equal(["call", "LoadArgument 0", "after", "finally"], Lines(_planner.Plan(Argument(Int32Type, marshalAs: UnmanagedType.I4))));
        Rejects("", () => _planner.Plan(Argument(Int32Type, marshalAs: UnmanagedType.LPStr)));
    }

    // An object is a primitive type of the signature encoding, and no kind passes one.
    [Fact]
    public void AnObjectOrAStructIsAnotherKinds()
    {
        Assert.Null(_planner.Plan(Argument(ObjectType)));
        Assert.Null(_planner.Plan(Argument(PairType)));
    }

    [Fact]
    public void TheLastPlannerPassesAnything() =>
        Assert.Equal(["call", "LoadArgument 0", "after", "finally"], Lines(new PassThroughArgumentPlanner().Plan(Argument(PairType))));
}
