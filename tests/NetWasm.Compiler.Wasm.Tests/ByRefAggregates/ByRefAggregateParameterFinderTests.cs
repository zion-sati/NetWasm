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

public sealed class ByRefAggregateParameterFinderTests
{
    private static StructuredMethodHeader Header(bool isStatic, params CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [.. parameters]);
        var method = new MethodDefinitionModel(new(new("aggregate-actor-tests"), 0x06000002), TypeKey, "M", isStatic, signature, 1);
        return new(method, null, 8, [], [], []);
    }

    private static readonly CliTypeIdentity ByRefBuffer = CliTypeIdentity.ManagedByReference(Aggregate);

    private static Dictionary<int, ManagedByRefAggregateParameterPlan> Find(
        AggregateFixture fixture, bool isStatic, params CliTypeIdentity[] parameters) =>
        new ByRefAggregateParameterFinder(new Arguments { Parameters = parameters }, fixture, new PromotableAggregateDecider())
            .Find(Header(isStatic, parameters));

    [Fact]
    public void FindsTheByReferenceAggregateParametersByArgumentIndex()
    {
        var found = Find(new AggregateFixture(), false, CliTypeIdentity.ManagedByReference(IntType), ByRefBuffer, Aggregate);

        Assert.Equal([2], found.Keys);
        Assert.Equal(8, found[2].Size);
        Assert.Equal(2, found[2].StorageSlots.Length);
    }

    [Fact]
    public void TakesAnInstantiatedMethodsOwnSignature()
    {
        var header = Header(true, IntType);
        var signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [ByRefBuffer]);
        header = header with { MethodInstance = new(header.Method, IntType, [], signature) };

        var found = new ByRefAggregateParameterFinder(new Arguments { Parameters = [ByRefBuffer] }, new AggregateFixture(),
            new PromotableAggregateDecider()).Find(header);

        Assert.Equal([0], found.Keys);
    }

    [Fact]
    public void WantsTheCallersAddressWordAlignedAndTheAggregatePromotable()
    {
        Assert.Empty(Find(new AggregateFixture { Alignment = 2 }, true, ByRefBuffer));
        Assert.Empty(Find(new AggregateFixture { Size = 24 }, true, ByRefBuffer));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var f = new AggregateFixture();
        var decider = new PromotableAggregateDecider();
        Assert.Throws<ArgumentNullException>(() => new ByRefAggregateParameterFinder(null!, f, decider));
        Assert.Throws<ArgumentNullException>(() => new ByRefAggregateParameterFinder(new Arguments(), null!, decider));
        Assert.Throws<ArgumentNullException>(() => new ByRefAggregateParameterFinder(new Arguments(), f, null!));
    }

    private sealed class Arguments : IArgumentSignatureTypeResolver
    {
        public CliTypeIdentity[] Parameters { get; set; } = [];

        public CliTypeIdentity Resolve(StructuredMethodHeader header, int index) =>
            !header.Method.IsStatic && index == 0
                ? CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference)
                : Parameters[index - (header.Method.IsStatic ? 0 : 1)];
    }
}
