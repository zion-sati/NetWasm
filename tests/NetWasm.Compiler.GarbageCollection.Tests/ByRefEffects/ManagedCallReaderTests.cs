// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection.Tests.ByRefEffects;

public sealed class ManagedCallReaderTests
{
    [Fact]
    public void ADefinitionsArgumentsAreTheTopOfTheStackAndItHasNoIdentity()
    {
        var method = ByRefFixtures.Method(2, ByRefFixtures.Void, ByRefFixtures.PairAddress, ByRefFixtures.PairAddress);

        var call = Read(method, CilOperation.Call, ByRefFixtures.Entity(method), [[9], [0], [1]]);

        Assert.Same(method, call.Definition);
        Assert.Null(call.Identity);
        AssertArguments(call, (0, 0), (1, 1));
    }

    [Fact]
    public void AnInstancesReceiverIsArgumentZero()
    {
        var method = ByRefFixtures.Method(2, ByRefFixtures.Void, ByRefFixtures.PairAddress) with { IsStatic = false };
        var instance = ByRefFixtures.Instance(method);

        var call = Read(method, CilOperation.CallVirtual, new CilOperand.MethodInstance(instance), [[0], [1]]);

        Assert.Equal(instance.CanonicalName, call.Identity);
        AssertArguments(call, (0, 0), (1, 1));
    }

    [Fact]
    public void AConstructorsNewObjectIsNotOnTheStack()
    {
        var method = ByRefFixtures.Method(2, ByRefFixtures.Void, ByRefFixtures.PairAddress) with { IsStatic = false };

        AssertArguments(Read(method, CilOperation.NewObject, ByRefFixtures.Entity(method), [[7]]), (1, 7));
    }

    [Fact]
    public void RejectsMissingMethods() => Assert.Throws<ArgumentNullException>(() => new ManagedCallReader(null!));

    private static ManagedCall Read(MethodDefinitionModel method, CilOperation operation, CilOperand operand,
        IReadOnlyList<ImmutableHashSet<int>> stack) =>
        new ManagedCallReader(new Methods(method)).Read(ByRefFixtures.I(0, operation, operand), stack);

    // Each argument, with its one origin.
    private static void AssertArguments(ManagedCall call, params (int Argument, int Origin)[] arguments) =>
        Assert.Equal(arguments, call.Arguments.OrderBy(pair => pair.Key).Select(pair => (pair.Key, pair.Value.Single())));
}
