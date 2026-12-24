// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class FactoryGainDeciderTests
{
    private static readonly MethodInstanceModel One = Constructor(1);
    private static readonly MethodInstanceModel Other = One with { DeclaringType = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference) };

    // The body makes one object and the call brings another of its class.
    [Theory]
    [InlineData(1, 0, true)]
    [InlineData(1, 5, true)]
    [InlineData(2, 0, false)]
    public void TheObjectsTheCallsBroughtMustGo(int left, int another, bool gains) =>
        Assert.Equal(gains, Decider().Gains(Makes((One, 1)), Makes((One, 2)), Makes((One, left), (Other, another))));

    // The bodies inlined after may bring more of a class the body makes, when the calls themselves brought none of it.
    [Fact]
    public void OnlyTheClassesTheCallsBroughtAreWeighed() =>
        Assert.True(Decider().Gains(Makes((One, 1), (Other, 1)), Makes((One, 2), (Other, 1)), Makes((One, 1), (Other, 3))));

    // The body is only larger then, however many objects the fusions after it removed.
    [Fact]
    public void CallsThatBroughtNoObjectGainNothing() =>
        Assert.False(Decider().Gains(Makes((One, 1)), Makes((One, 1)), Makes()));

    // What replacing alone takes out counts on neither side.
    [Fact]
    public void ObjectsThatGoInAnyCaseAreNotCounted() =>
        Assert.True(Decider(Makes()).Gains(Makes((One, 1)), Makes((One, 2)), Makes((One, 2))));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var body = Makes();

        Assert.Throws<ArgumentNullException>(() => new FactoryGainDecider(null!, new Counter()));
        Assert.Throws<ArgumentNullException>(() => new FactoryGainDecider(new Replacer(null), null!));
        Assert.Throws<ArgumentNullException>(() => Decider().Gains(null!, body, body));
        Assert.Throws<ArgumentNullException>(() => Decider().Gains(body, null!, body));
        Assert.Throws<ArgumentNullException>(() => Decider().Gains(body, body, null!));
    }

    private static FactoryGainDecider Decider(CilMethodBody? replaced = null) => new(new Replacer(replaced), new Counter());

    private sealed class Replacer(CilMethodBody? replaced) : INonEscapingAllocationReplacer
    {
        public CilMethodBody Rewrite(CilMethodBody body) => replaced ?? body;
    }

    private static CilMethodBody Makes(params (MethodInstanceModel Constructor, int Count)[] made)
    {
        var code = new CilBuilder();
        foreach (var (constructor, count) in made)
        {
            for (var index = 0; index < count; index++) code.New(0, constructor);
        }
        return Body(code.Return());
    }

    // Counts every object by its class.
    private sealed class Counter : IReplaceableObjectCounter
    {
        public IReadOnlyDictionary<string, int> Count(CilMethodBody body) => body.Instructions
            .Where(static instruction => instruction.Operation == CilOperation.NewObject)
            .GroupBy(static instruction => ((CilOperand.MethodInstance)instruction.Operand).Value.DeclaringType.CanonicalName)
            .ToDictionary(static made => made.Key, static made => made.Count());
    }
}
