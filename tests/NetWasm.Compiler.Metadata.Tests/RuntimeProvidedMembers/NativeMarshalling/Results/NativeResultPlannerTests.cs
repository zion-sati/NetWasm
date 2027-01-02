// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results;
using static NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling.SignatureTypes;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling.Results;

public sealed class NativeResultPlannerTests
{
    [Fact]
    public void AStructTheDeclarationLoweredReturnsThroughItsCopy()
    {
        var planner = new StructResultPlanner(new NativeStructCopierResolver(new Copiers(new EmptyCopier()), ConversionStubs.Members()));

        Assert.False(planner.Plan(Result(PairType, throughPointer: true))!.Leading.IsEmpty);
        Assert.True(planner.Plan(Result(PairType, native: Int32Type))!.Leading.IsEmpty);
        Assert.Null(planner.Plan(Result(PairType)));
        Assert.Null(planner.Plan(Result(Int32Type)));
    }

    [Fact]
    public void ABoolOrStringConverts()
    {
        var scalars = new ScalarResultPlanner(new NativeScalarFormResolver(), ConversionStubs.Members());
        var strings = new StringResultPlanner(new NativeStringFormResolver(), ConversionStubs.Members());

        Assert.NotNull(scalars.Plan(Result(BoolType)));
        Assert.Null(scalars.Plan(Result(Int32Type)));
        Rejects("", () => scalars.Plan(Result(BoolType, UnmanagedType.LPStr)));
        var text = strings.Plan(Result(StringType, UnmanagedType.LPWStr))!;
        Assert.Contains("PtrToStringUni", ConversionStubs.Lines(text, text.Store));
        Assert.Null(strings.Plan(Result(Int32Type)));
        Rejects("", () => strings.Plan(Result(StringType, UnmanagedType.I4)));
    }

    [Fact]
    public void AValueReturnsAsItIs()
    {
        var planner = new ValueResultPlanner();

        Assert.Single(planner.Plan(Result(Int32Type))!.Locals);
        Assert.Single(planner.Plan(Result(PairType))!.Locals);
        Assert.Empty(planner.Plan(Result(CliTypeIdentity.FromStackKind(CliValueKind.Void)))!.Locals);
        Assert.Null(planner.Plan(Result(ObjectType)));
        Assert.Null(planner.Plan(Result(HandleType)));
        Rejects("", () => planner.Plan(Result(Int32Type, UnmanagedType.LPStr)));
        Rejects("A HandleRef cannot be a native result.", () => planner.Plan(Result(HandleRefType)));
    }

    [Fact]
    public void ADelegateReturnsFromItsPointer()
    {
        var delegates = new NamedDelegateTypes();
        var type = delegates.Add("Callback");
        var planner = new DelegateResultPlanner(delegates, ConversionStubs.Members());

        Assert.Equal(2, planner.Plan(Result(type))!.Locals.Length);
        Assert.Null(planner.Plan(Result(HandleType)));
    }

    [Fact]
    public void AHandleIsMadeForTheResult()
    {
        var handles = new Handles(HandleKind.Critical);

        Assert.NotNull(new HandleResultPlanner(handles, handles, ConversionStubs.Members()).Plan(Result(HandleType)));
        Assert.Equal(["result"], handles.Positions);
        var none = new Handles(null);
        Rejects("A native result of a reference type must be", () => new HandleResultPlanner(none, none, ConversionStubs.Members()).Plan(Result(ObjectType)));
    }
}
