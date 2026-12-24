// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Tests.Aggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
using static NetWasm.Compiler.Wasm.Tests.Aggregates.AggregateFixture;

namespace NetWasm.Compiler.Wasm.Tests.ByRefAggregates;

public sealed class ByRefCallPurityDeciderTests
{
    private static readonly MethodInstanceModel Target = new(
        new(new(new("aggregate-actor-tests"), 0x06000003), TypeKey, "Target", true, MethodSignatureModel.Create(CliValueKind.Void), 1),
        CliTypeIdentity.Named(new("aggregate-actor-tests"), "Tests", "Container", false), [],
        MethodSignatureModel.Create(CliValueKind.Void));

    private static bool Decide(ManagedCallOperation? operation, RuntimeIntrinsic? intrinsic)
    {
        var calls = operation is { } kind
            ? ImmutableDictionary<ManagedCallSiteKey, ManagedCallSite>.Empty.Add(new(Caller, 3),
                new(new(Caller, 3), kind, new(Target.CanonicalName), Target, null))
            : ImmutableDictionary<ManagedCallSiteKey, ManagedCallSite>.Empty;
        var method = Method([Aggregate], [[(I(3, CilOperation.Call), 0)]]);
        return new ByRefCallPurityDecider(new Registry(intrinsic))
            .Decide(new(method, Caller, Lookups.Of(calls), true), I(3, CilOperation.Call));
    }

    [Fact]
    public void OnlyADirectCallOfTheDivisionIntrinsicIsPure()
    {
        Assert.True(Decide(ManagedCallOperation.Direct, RuntimeIntrinsic.IntegerDivRem));
        Assert.False(Decide(null, RuntimeIntrinsic.IntegerDivRem));
        Assert.False(Decide(ManagedCallOperation.Virtual, RuntimeIntrinsic.IntegerDivRem));
        Assert.False(Decide(ManagedCallOperation.Direct, null));
        Assert.False(Decide(ManagedCallOperation.Direct, default(RuntimeIntrinsic) == RuntimeIntrinsic.IntegerDivRem
            ? RuntimeIntrinsic.IntegerDivRem + 1 : default));
    }

    [Fact]
    public void RejectsAMissingRegistry() => Assert.Throws<ArgumentNullException>(() => new ByRefCallPurityDecider(null!));

    private sealed class Registry(RuntimeIntrinsic? known) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = known ?? default;
            return known is not null;
        }
    }
}
