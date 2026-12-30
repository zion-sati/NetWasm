// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

// Where makes an object of the one argument it takes, Use makes none.
public sealed class ObjectFactoryCallFinderTests
{
    private static readonly MethodInstanceModel Where = Taking("Where", CliValueKind.ManagedReference);
    private static readonly MethodInstanceModel Use = Taking("Use", CliValueKind.Void);

    private static MethodInstanceModel Taking(string name, CliValueKind returned)
    {
        var method = Method(name.Length, name, isStatic: true, Pair, Pair);
        var signature = method.Signature with { ReturnType = returned };
        return method with { Signature = signature, Definition = method.Definition with { Signature = signature } };
    }

    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly ITypedStackValidator Stacks = ValidatedStacks.Create();
    private static readonly StackValueOriginAnalysis Origins = new();

    private static ObjectFactoryCallFinder Finder() => new(new OperandMethodResolver(), new Named(), Graphs, Stacks, Origins);

    private static string[] Find(CilBuilder code) =>
        [.. Finder().Find(Body(code)).Select(static group => string.Join(",", group.Order()))];

    private static CilBuilder Call(CilBuilder code, MethodInstanceModel method, CilOperation operation = CilOperation.Call) =>
        code.Op(operation, new CilOperand.MethodInstance(method));

    [Fact]
    public void EachCallThatMakesAnObjectIsAGroupInOrder() =>
        Assert.Equal(["1", "4"], Find(Call(Call(Call(Call(new CilBuilder().Load(0), Where), Use).Load(0), Where), Use).Return()));

    // source.Where().Where(): only the last one's object is used here.
    [Fact]
    public void CallsThatMakeEachOthersArgumentsAreOneGroup() =>
        Assert.Equal(["1,2,3", "6"],
            Find(Call(Call(Call(Call(Call(Call(new CilBuilder().Load(0), Where), Where), Where), Use).Load(1), Where), Use).Return()));

    // source.Where(..).Where(..): the first one's object waits while the second's delegate is made, if it was not before.
    [Fact]
    public void AnObjectThatWaitsAcrossABranchIsInItsConsumersGroup() =>
        Assert.Equal(["1,5"],
            Find(Call(Call(Call(new CilBuilder().Load(0), Where).Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "made")
                .Op(CilOperation.Nop).Label("made"), Where), Use).Return()));

    // Used twice, or by a call that makes nothing, it starts no group with what follows.
    [Fact]
    public void AnObjectAnotherInstructionAlsoTakesIsAGroupOfItsOwn() =>
        Assert.Equal(["1", "3"],
            Find(Call(Call(Call(Call(new CilBuilder().Load(0), Where).Op(CilOperation.Duplicate), Where), Use), Use).Return()));

    // Whichever branch runs, another call takes it.
    [Fact]
    public void AnObjectOneOfTwoCallsTakesIsAGroupOfItsOwn() =>
        Assert.Equal(["1", "4", "7"],
            Find(Call(Call(Call(Call(Call(new CilBuilder().Load(0), Where).Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "other"),
                Where), Use).Return().Label("other"), Where), Use).Return()));

    // A callvirt of a method that is not virtual, or is final, only checks its receiver.
    [Fact]
    public void ACallvirtCountsWhereItReachesOneMethod()
    {
        Assert.Equal(["1"], Find(Virtually(Where)));
        Assert.Empty(Find(Virtually(Where with { Definition = Where.Definition with { IsVirtual = true } })));
        Assert.Equal(["1"], Find(Virtually(Where with { Definition = Where.Definition with { IsVirtual = true, IsFinal = true } })));
        Assert.Empty(Find(Virtually(Where with { DeclaringType = Point })));

        static CilBuilder Virtually(MethodInstanceModel method) =>
            Call(Call(new CilBuilder().Load(0), method, CilOperation.CallVirtual), Use).Return();
    }

    // The one is called on an address, the other is the call that the request is for: no code may come before either.
    [Fact]
    public void ACallThatBelongsWithTheInstructionBeforeItIsNone()
    {
        var request = Taking("CallDirectVirtual", CliValueKind.Void);
        request = request with { DeclaringType = CliTypeIdentity.Named(ObjectReplacementFixtures.Assembly, "System.Runtime.CompilerServices", "RuntimeAsync", false) };

        Assert.Empty(Find(Call(Call(new CilBuilder().Load(0).Op(CilOperation.Constrained, new CilOperand.TypeIdentity(Pair)), Where, CilOperation.CallVirtual), Use).Return()));
        Assert.Equal(["3"], Find(Call(Call(Call(new CilBuilder().Load(0).Load(0), Use), Where, CilOperation.CallVirtual), Use).Return()));
        Assert.Empty(Find(Call(Call(Call(new CilBuilder().Load(0).Load(0), request), Where, CilOperation.CallVirtual), Use).Return()));
    }

    [Fact]
    public void CallsThatMakeNoneAreNone()
    {
        Assert.Empty(Find(Call(new CilBuilder().Load(0), Use).Return()));
        Assert.Empty(Find(new CilBuilder().Op(CilOperation.Call, new CilOperand.None()).Return()));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var methods = new OperandMethodResolver();

        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryCallFinder(null!, new Named(), Graphs, Stacks, Origins));
        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryCallFinder(methods, null!, Graphs, Stacks, Origins));
        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryCallFinder(methods, new Named(), null!, Stacks, Origins));
        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryCallFinder(methods, new Named(), Graphs, null!, Origins));
        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryCallFinder(methods, new Named(), Graphs, Stacks, null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));
    }

    private sealed class Named : IObjectFactoryClassifier
    {
        public bool Makes(MethodInstanceModel method) => method.Definition.Name == "Where";
    }
}
