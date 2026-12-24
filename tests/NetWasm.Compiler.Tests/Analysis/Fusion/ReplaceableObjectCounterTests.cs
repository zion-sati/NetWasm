// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class ReplaceableObjectCounterTests
{
    private static readonly CliTypeIdentity Other = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);

    // The constructor 3 makes an object that cannot be replaced.
    [Fact]
    public void ObjectsAreCountedByClass()
    {
        var body = Body(new CilBuilder()
            .New(0, Constructor(1)).New(0, Constructor(1) with { DeclaringType = Other }).New(0, Constructor(2)).New(0, Constructor(3)).Return());

        Assert.Equal([(Pair.CanonicalName, 2), (Other.CanonicalName, 1)],
            new ReplaceableObjectCounter(new Constructions()).Count(body).Select(static made => (made.Key, made.Value)));
    }

    [Fact]
    public void TheReaderAndTheBodyAreRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ReplaceableObjectCounter(null!));
        Assert.Throws<ArgumentNullException>(() => new ReplaceableObjectCounter(new Constructions()).Count(null!));
    }

    private sealed class Constructions : IReplaceableConstructionReader
    {
        public ReplaceableConstruction? Read(CilInstruction instruction) =>
            instruction is { Operation: CilOperation.NewObject, Operand: CilOperand.MethodInstance { Value: var constructor } } &&
            constructor.Definition.Key != Constructor(3).Definition.Key
                ? new(constructor.DeclaringType, constructor, [])
                : null;
    }
}
