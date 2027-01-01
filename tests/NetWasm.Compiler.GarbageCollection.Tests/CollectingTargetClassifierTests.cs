// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using static NetWasm.Compiler.GarbageCollection.Tests.DispatchedCalls;

namespace NetWasm.Compiler.GarbageCollection.Tests;

public sealed class CollectingTargetClassifierTests
{
    // A target collects where the method does, as a runtime call or by itself, or where its type's initializer, which the
    // call may run, does.
    [Theory]
    [InlineData(false, false, false, false, false)]
    [InlineData(true, false, false, false, true)]
    [InlineData(false, true, false, false, true)]
    [InlineData(false, false, true, false, false)]
    [InlineData(false, false, false, true, false)]
    [InlineData(false, false, true, true, true)]
    public void ATargetCollectsWhereItsMethodOrItsInitializerDoes(bool allocates, bool runtime, bool initializes, bool initializerAllocates, bool expected)
    {
        var target = Target(1);

        Assert.Equal(expected, Classifier(runtime, initializes, initializerAllocates)
            .Collects(target, Request(allocates ? [target.Method] : [])));
    }

    // A method of a generic instantiation is looked up by its name.
    [Fact]
    public void AnInstantiationsMethodIsLookedUpByName()
    {
        var target = Target(1, constructed: true);

        Assert.True(Classifier().Collects(target, Request([target.Method])));
        Assert.False(Classifier().Collects(target, Request([Target(1).Method])));
    }

    [Fact]
    public void NeedsItsPartsATargetAndARequest()
    {
        var facts = new Facts(false, false, false);
        Assert.Throws<ArgumentNullException>(() => new CollectingTargetClassifier(null!, facts, facts));
        Assert.Throws<ArgumentNullException>(() => new CollectingTargetClassifier(facts, null!, facts));
        Assert.Throws<ArgumentNullException>(() => new CollectingTargetClassifier(facts, facts, null!));
        Assert.Throws<ArgumentNullException>(() => Classifier().Collects(null!, Request([])));
        Assert.Throws<ArgumentNullException>(() => Classifier().Collects(Target(1), null!));
    }

    private static CollectingTargetClassifier Classifier(bool runtime = false, bool initializes = false, bool initializerAllocates = false)
    {
        var facts = new Facts(runtime, initializes, initializerAllocates);
        return new CollectingTargetClassifier(facts, facts, facts);
    }

    private sealed class Facts(bool runtime, bool initializes, bool initializerAllocates) : IRuntimeAllocationSafepointClassifier,
        IMethodInitializationTriggerClassifier, ITypeInitializerAllocationClassifier
    {
        public bool Classify(MethodInstanceModel method) => runtime;

        public bool Classify(MethodDefinitionModel method, ITypeRepository types) => throw new NotSupportedException();

        public bool Classify(MethodDefinitionModel method) => initializes;

        public bool IsAllocating(EntityKey type, CliTypeIdentity? declaringType, IMembership<EntityKey> methods, IMembership<string> constructedMethods) =>
            initializerAllocates;
    }
}
