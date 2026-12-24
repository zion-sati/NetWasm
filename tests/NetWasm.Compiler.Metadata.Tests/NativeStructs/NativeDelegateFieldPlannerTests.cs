// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStructs;
using static NetWasm.Compiler.Metadata.Tests.NativeStructs.NativeFieldFixtures;

namespace NetWasm.Compiler.Metadata.Tests.NativeStructs;

public sealed class NativeDelegateFieldPlannerTests
{
    private readonly NativeStructSource _structs = new();

    private PlannedNativeField? Plan(CliTypeIdentity type, UnmanagedType? marshalAs = null, int pointerSize = 8) =>
        new NativeDelegateFieldPlanner(_structs).Plan(Declared(type, marshalAs), Pass(pointerSize, structure: false), new FixedTypePlanner(null));

    private CliTypeIdentity Handler(int arity = 0, bool isDelegate = true)
    {
        var type = _structs.Add("Handler", [], valueType: false);
        _structs.Change(type, definition => definition with { IsDelegate = isDelegate, GenericArity = arity });
        return type;
    }

    [Theory]
    [InlineData(null)]
    [InlineData(UnmanagedType.FunctionPtr)]
    public void ADelegateIsAFunctionPointer(UnmanagedType? marshalAs)
    {
        var handler = Handler();

        Assert.Equal((NativeReferenceKind.Delegate, 0, 0, 8, 8), Reference(Plan(handler, marshalAs)));
        Assert.Equal((NativeReferenceKind.Delegate, 0, 0, 4, 4), Reference(Plan(handler, marshalAs, pointerSize: 4)));
    }

    [Fact]
    public void AnythingElseIsNoField()
    {
        Assert.Null(Plan(Handler(), UnmanagedType.LPStr));
        Assert.Null(Plan(Handler(arity: 1)));
        Assert.Null(Plan(Handler(isDelegate: false)));
        Assert.Null(Plan(Class("Unknown")));
        Assert.Null(Plan(CliTypeIdentity.SzArray(I4)));
        Assert.Null(Plan(Struct("Value")));
    }

    [Fact]
    public void ItsInputsAreRequired()
    {
        var types = new FixedTypePlanner(null);
        var planner = new NativeDelegateFieldPlanner(_structs);

        Assert.Throws<ArgumentNullException>("structs", () => new NativeDelegateFieldPlanner(null!));
        Assert.Throws<ArgumentNullException>("field", () => planner.Plan(null!, Pass(), types));
        Assert.Throws<ArgumentNullException>("pass", () => planner.Plan(Declared(I4), null!, types));
    }
}
