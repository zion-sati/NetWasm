// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Inlining.Initialization;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Initialization;

public sealed class WholeInitializationDeciderTests
{
    private readonly WholeInitializationDecider _decider = new();

    [Fact]
    public void ItNeedsABody() => Assert.Throws<ArgumentNullException>(() => _decider.InitializesWhole(null!, 0, 0));

    // initobj on the local's address, or a constructor of its type taking it as this after only plain pushes,
    // initializes it whole; an address that goes anywhere else may be read through.
    [Theory]
    [InlineData("initobj", true)]
    [InlineData("constructor", true)]
    [InlineData("constructor of another type", false)]
    [InlineData("constructor reading the local", false)]
    [InlineData("constructor after a computation", false)]
    [InlineData("constructor with another arity", false)]
    [InlineData("static method", false)]
    [InlineData("address escapes", false)]
    [InlineData("address at the end", false)]
    public void AnAddressInitializesOnlyThroughInitobjOrItsConstructor(string shape, bool initializes)
    {
        CilInstruction[] start = [I(0, CilOperation.LoadLocalAddress, Local(0))];
        CilInstruction[] middle = shape switch
        {
            "initobj" => [I(1, CilOperation.InitializeObject, new CilOperand.TypeIdentity(Point))],
            "constructor" => [I(1, CilOperation.LoadArgument, Local(0)), I(2, CilOperation.Call, Constructor(Point, 1))],
            "constructor of another type" =>
                [I(1, CilOperation.LoadArgument, Local(0)), I(2, CilOperation.Call, Constructor(Other, 1))],
            "constructor reading the local" =>
                [I(1, CilOperation.LoadLocal, Local(0)), I(2, CilOperation.Call, Constructor(Point, 1))],
            "constructor after a computation" =>
                [I(1, CilOperation.LoadArgument, Local(0)), I(2, CilOperation.Negate), I(3, CilOperation.Call, Constructor(Point, 1))],
            "constructor with another arity" => [I(1, CilOperation.Call, Constructor(Point, 1))],
            "static method" => [I(1, CilOperation.Call, Constructor(Point, 0, isStatic: true))],
            "address escapes" => [I(1, CilOperation.Pop)],
            _ => [],
        };
        var tail = shape == "address at the end"
            ? Array.Empty<CilInstruction>()
            : [I(10, CilOperation.LoadLocal, Local(0)), I(11, CilOperation.Return)];
        var body = Body([Point], [.. start, .. middle, .. tail]);

        Assert.Equal(initializes, _decider.InitializesWhole(body, 0, 0));
    }

    // A constructor's other arguments may be any plain pushes, another local's value included; a second address of the
    // local before the call may reach it, and another local's address is no plain push.
    [Theory]
    [InlineData("pushes", true)]
    [InlineData("another local", true)]
    [InlineData("the local's address again", false)]
    [InlineData("another local's address", false)]
    public void AConstructorsArgumentsArePlainPushesNotReachingTheLocal(string shape, bool initializes)
    {
        CilInstruction[] arguments = shape switch
        {
            "pushes" =>
            [
                I(3, CilOperation.LoadInt64, new CilOperand.ConstantI8(1)), I(4, CilOperation.LoadFloat32, new CilOperand.ConstantF4(1)),
                I(5, CilOperation.LoadFloat64, new CilOperand.ConstantF8(1)), I(6, CilOperation.LoadNull),
                I(7, CilOperation.LoadString, new CilOperand.UserString("x")),
                I(8, CilOperation.LoadStaticField, new CilOperand.Entity(new EntityKey(Assembly, 0x04000001))),
            ],
            "another local" => [I(3, CilOperation.LoadLocal, Local(1))],
            "another local's address" => [I(3, CilOperation.LoadLocalAddress, Local(1))],
            _ => [I(3, CilOperation.LoadLocalAddress, Local(0))],
        };
        // local 1 = 0; ldloca 0; <arguments>; call Point::.ctor; ldloc 0; ret
        var body = Body([Point, Integer],
        [
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(1, CilOperation.StoreLocal, Local(1)),
            I(2, CilOperation.LoadLocalAddress, Local(0)), .. arguments,
            I(10, CilOperation.Call, Constructor(Point, arguments.Length)),
            I(11, CilOperation.LoadLocal, Local(0)), I(12, CilOperation.Return),
        ]);

        Assert.Equal(initializes, _decider.InitializesWhole(body, 2, 0));
    }
}
