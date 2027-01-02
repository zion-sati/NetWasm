// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class FusionGainDeciderTests
{
    private static readonly MethodInstanceModel One = Constructor(1);
    private static readonly MethodInstanceModel Other = One with { DeclaringType = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference) };

    // Fewer of one class is a gain, whatever an inlined body makes of another; as many of each is none.
    [Theory]
    [InlineData(1, 0, true)]
    [InlineData(1, 5, true)]
    [InlineData(0, 0, true)]
    [InlineData(2, 0, false)]
    [InlineData(2, 5, false)]
    [InlineData(3, 0, false)]
    public void FewerObjectsOfAClassAreAGain(int left, int brought, bool gains) =>
        Assert.Equal(gains, new FusionGainDecider(new Counter()).Gains(Makes((One, 2)), Makes((One, left), (Other, brought))));

    [Fact]
    public void TheCounterAndTheBodiesAreRequired()
    {
        var body = Makes();

        Assert.Throws<ArgumentNullException>(() => new FusionGainDecider(null!));
        Assert.Throws<ArgumentNullException>(() => new FusionGainDecider(new Counter()).Gains(null!, body));
        Assert.Throws<ArgumentNullException>(() => new FusionGainDecider(new Counter()).Gains(body, null!));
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
