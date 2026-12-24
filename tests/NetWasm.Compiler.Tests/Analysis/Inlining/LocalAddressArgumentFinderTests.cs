// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining;

// The positions count the callee's parameters, its instance first, whatever else the caller's stack holds below them.
public sealed class LocalAddressArgumentFinderTests
{
    private const CliValueKind A = CliValueKind.ManagedAddress;
    private const CliValueKind N = CliValueKind.I4;

    private static readonly CliTypeIdentity Class = CliTypeIdentity.Named(Assembly, "Fixture", "Class", isValueType: false);

    private readonly LocalAddressArgumentFinder _finder = new();

    // ldc; ldloca; ldarga; ldc; call
    [Theory]
    [InlineData("static, three parameters", "0,1")]
    [InlineData("static, one parameter", "")]
    [InlineData("instance, two parameters", "0,1")]
    [InlineData("static, four parameters", "1,2")]
    public void AnAddressPushedForTheCallIsFoundAtItsParameter(string callee, string expected)
    {
        var producers = Producers(
            Body([Point],
            [
                I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(1, CilOperation.LoadLocalAddress, Local(0)),
                I(2, CilOperation.LoadArgumentAddress, Local(1)), I(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
                I(4, CilOperation.Call), I(5, CilOperation.Return),
            ]),
            [], [N], [N, A], [N, A, A], [N, A, A, N], []);
        var method = callee switch
        {
            "static, three parameters" => Instance("M", true, Integer, Integer, Integer),
            "static, one parameter" => Instance("M", true, Integer),
            "instance, two parameters" => Instance("M", false, Integer, Integer),
            _ => Instance("M", true, Integer, Integer, Integer, Integer),
        };

        Assert.Equal(expected, Positions(producers, 4, method));
    }

    // The instance newobj makes is the constructor's first parameter and is no argument of the call: a value type's is a
    // temporary of the caller, passed by address.
    [Theory]
    [InlineData(true, "0,1")]
    [InlineData(false, "1")]
    public void AConstructorsInstanceIsATemporaryOfAValueType(bool isValueType, string expected)
    {
        var producers = Producers(
            Body([Point], [I(0, CilOperation.LoadLocalAddress, Local(0)), I(1, CilOperation.NewObject), I(2, CilOperation.Return)]),
            [], [A], []);

        Assert.Equal(expected, Positions(producers, 1, Constructor(isValueType ? Point : Class, 1).Value));
    }

    // An argument pushed before a join is the address of the local every way in pushed.
    [Fact]
    public void AnArgumentPushedBeforeAJoinIsReadThroughIt()
    {
        var producers = Producers(
            Body([Point],
            [
                I(0, CilOperation.LoadLocalAddress, Local(0)), I(1, CilOperation.Branch, Target(2)), I(2, CilOperation.Call),
                I(3, CilOperation.Return),
            ]),
            [], [A], [A], []);
        var method = Instance("M", true, Integer);

        Assert.Equal("", Positions(producers, 2, method));
        Assert.Equal("0", Positions(producers, 2, method, joined: 0));
        Assert.Equal("", Positions(producers, 2, method, joined: 1));
    }

    [Fact]
    public void AnUnreachableCallHasNone() => Assert.Equal("", Positions(
        Producers(Body([Point], [I(0, CilOperation.LoadLocalAddress, Local(0)), I(1, CilOperation.Call)]), [], null),
        1, Instance("M", true, Integer)));

    [Fact]
    public void RejectsMissingInputs()
    {
        var producers = Producers(Body([], [I(0, CilOperation.Call)]), []);
        var method = Instance("M", true);
        Assert.Throws<ArgumentNullException>(() => _finder.Find(null!, 0, method, new Joined(null)));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(producers, 0, null!, new Joined(null)));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(producers, 0, method, null!));
    }

    private string Positions(StackSlotProducers producers, int call, MethodInstanceModel method, int? joined = null) =>
        string.Join(',', _finder.Find(producers, call, method, new Joined(joined)).Order());

    private sealed class Joined(int? producer) : IJoinedLocalAddresses
    {
        public int? Producer(int consumer, int slot) => producer;
    }
}
