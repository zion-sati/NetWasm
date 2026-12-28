// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class HeldObjectCallReaderTests
{
    private static readonly MethodInstanceModel Declared = Virtual(Method(2, "Dispose", isStatic: false, Other));
    private static readonly MethodInstanceModel Exact = Virtual(Method(3, "Dispose", isStatic: false, Pair));
    private static readonly NonFallthroughEntryFinder Entries = new();
    private static readonly OperandCalledMethodResolver Called = new();
    private readonly Targets _targets = new();

    private static MethodInstanceModel Virtual(MethodInstanceModel method) => method with { Definition = method.Definition with { IsVirtual = true } };

    private static CilBuilder Call(CilBuilder code, MethodInstanceModel method, CilOperation operation = CilOperation.CallVirtual) =>
        code.Op(operation, new CilOperand.MethodInstance(method));

    private static NullOrObjectLocal Held(params int[] objects) => new(1, 0, Pair, 1, [], [], [], [.. objects]);

    private IReadOnlyDictionary<int, MethodInstanceModel> Read(CilMethodBody body, params int[] objects) =>
        new HeldObjectCallReader(Entries, Called, _targets).Read(body, Held(objects));

    [Fact]
    public void AVirtualCallOnTheObjectReachesItsClassesMethod()
    {
        var body = Body(Call(Call(new CilBuilder().Load(1), Declared).Load(1), Declared).Return());

        Assert.Equal([(1, Exact), (3, Exact)], Read(body, 0, 2).Select(static call => (call.Key, call.Value)).Order());
        Assert.Equal([(Declared, Pair), (Declared, Pair)], _targets.Asked);
    }

    [Theory]
    [InlineData("no call")]
    [InlineData("a direct call")]
    [InlineData("a method that isn't virtual")]
    [InlineData("the object is no receiver")]
    [InlineData("another path calls it as well")]
    [InlineData("a method that can't be called directly")]
    public void AnyOtherUseStays(string use)
    {
        var load = new CilBuilder().Load(1);
        var body = Body((use switch
        {
            "no call" => load.Op(CilOperation.Pop),
            "a direct call" => Call(load, Declared, CilOperation.Call),
            "a method that isn't virtual" => Call(load, Method(2, "Dispose", isStatic: false, Other)),
            "the object is no receiver" => Call(load, Virtual(Method(2, "Equals", isStatic: false, Other, Other))),
            "another path calls it as well" => Call(load.Label("call"), Declared).Load(2).Branch(CilOperation.Branch, "call"),
            _ => Call(load, Declared),
        }).Return());
        if (use == "a method that can't be called directly") _targets.Target = null;

        Assert.Empty(Read(body, 0));
    }

    [Fact]
    public void ItNeedsItsInputsAndCollaborators()
    {
        Assert.Throws<ArgumentNullException>("entries", () => new HeldObjectCallReader(null!, Called, _targets));
        Assert.Throws<ArgumentNullException>("calledMethods", () => new HeldObjectCallReader(Entries, null!, _targets));
        Assert.Throws<ArgumentNullException>("targets", () => new HeldObjectCallReader(Entries, Called, null!));
        var reader = new HeldObjectCallReader(Entries, Called, _targets);
        Assert.Throws<ArgumentNullException>("body", () => reader.Read(null!, Held()));
        Assert.Throws<ArgumentNullException>("local", () => reader.Read(Body(new CilBuilder().Return()), null!));
    }

    private sealed class Targets : IExactTargetResolver
    {
        internal MethodInstanceModel? Target { get; set; } = Exact;
        internal List<(MethodInstanceModel Declaration, CliTypeIdentity Receiver)> Asked { get; } = [];

        public MethodInstanceModel? Resolve(MethodInstanceModel declaration, CliTypeIdentity receiver)
        {
            Asked.Add((declaration, receiver));
            return Target;
        }
    }
}
