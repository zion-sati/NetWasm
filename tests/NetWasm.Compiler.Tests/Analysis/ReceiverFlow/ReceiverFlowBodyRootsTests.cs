// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// A closure's bodies give the receiver flow their roots once each: a settle reads only the bodies added since the
// last, and again a body whose resumption stub or lowered body was not defined then. What it gives for the first
// time is what reading every body gives for the first time, in the same order.
public sealed class ReceiverFlowBodyRootsTests
{
    private static readonly AssemblyIdentity Fixture = new("BodyRootsFixture");

    [Fact]
    public void EachBodyIsReadOnce()
    {
        var constructor = Body(1, ".cctor");
        var lowered = Body(2, shape: static definition => definition with { RuntimeAsyncBodyOf = Key(90) });
        var plain = Body(3);
        var roots = new ReceiverFlowBodyRoots(new Dictionary<EntityKey, ManagedMethodBody>());
        var bodies = new List<ManagedMethodBody> { constructor, lowered, plain };

        Assert.Equal([lowered.Method], roots.Generated(bodies));
        Assert.Equal([constructor.Method], roots.StaticConstructors(bodies));
        Assert.Empty(roots.Generated(bodies));
        Assert.Empty(roots.StaticConstructors(bodies));

        var dispose = Body(4, shape: static definition => definition with { AsyncIteratorDisposeOf = Key(91) });
        var later = Body(5, ".cctor");
        var instance = Body(6, ".cctor", isStatic: false);
        bodies.AddRange([dispose, later, instance]);
        Assert.Equal([dispose.Method], roots.Generated(bodies));
        Assert.Equal([later.Method], roots.StaticConstructors(bodies));
    }

    // A runtime-async method's stub and lowered body come once the ledger defines them, ahead of the roots of bodies
    // added after the method's. One given before may come again: the engine takes it once.
    [Fact]
    public void ABodyAwaitingItsStubOrLoweredBodyGivesThemOnceDefined()
    {
        var definitions = new Dictionary<EntityKey, ManagedMethodBody>();
        var stub = Body(10);
        var inner = Body(11);
        var method = Body(12, shape: definition => definition with
        {
            RuntimeAsyncResumer = stub.Method.Definition.Key,
            RuntimeAsyncBody = inner.Method.Definition.Key,
        });
        var roots = new ReceiverFlowBodyRoots(definitions);
        Assert.Empty(roots.Generated([method]));

        definitions.Add(stub.Method.Definition.Key, stub);
        var dispose = Body(13, shape: static definition => definition with { AsyncIteratorDisposeOf = Key(92) });
        Assert.Equal([stub.Method, dispose.Method], roots.Generated([method, dispose]));

        definitions.Add(inner.Method.Definition.Key, inner);
        Assert.Equal([stub.Method, inner.Method], roots.Generated([method, dispose]));
        Assert.Empty(roots.Generated([method, dispose]));
    }

    // Settle by settle, the roots given for the first time are those reading every body gives for the first time.
    [Fact]
    public void TheFirstTimeRootsAreThoseOfReadingEveryBody()
    {
        var definitions = new Dictionary<EntityKey, ManagedMethodBody>();
        var stub = Body(20);
        var inner = Body(21);
        var awaiting = Body(22, shape: definition => definition with
        {
            RuntimeAsyncResumer = stub.Method.Definition.Key,
            RuntimeAsyncBody = inner.Method.Definition.Key,
        });
        var settles = new (ManagedMethodBody[] Added, ManagedMethodBody[] Defined)[]
        {
            ([Body(23, ".cctor"), awaiting, Body(24)], []),
            ([Body(25, shape: static definition => definition with { RuntimeAsyncBodyOf = Key(93) })], [stub]),
            ([], []),
            ([Body(26, ".cctor"), Body(27, shape: static definition => definition with { AsyncIteratorDisposeOf = Key(94) })], [inner]),
        };
        var roots = new ReceiverFlowBodyRoots(definitions);
        var bodies = new List<ManagedMethodBody>();
        HashSet<string> givenEach = new(StringComparer.Ordinal), givenOnce = new(StringComparer.Ordinal);
        foreach (var (added, defined) in settles)
        {
            bodies.AddRange(added);
            foreach (var body in defined) definitions.Add(body.Method.Definition.Key, body);
            var byName = bodies.ToDictionary(static body => body.Method.CanonicalName, StringComparer.Ordinal);
            var everyBody = ReceiverFlowBoundaries.Generated(byName, definitions, [])
                .Concat(ReceiverFlowBoundaries.Entries(byName, definitions, [], [])).ToArray();
            var onceEach = roots.Generated(bodies).Concat(roots.StaticConstructors(bodies)).ToArray();
            Assert.Equal(FirstTime(everyBody, givenEach), FirstTime(onceEach, givenOnce));
        }
        Assert.Equal(6, givenOnce.Count);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new ReceiverFlowBodyRoots(null!));
        var roots = new ReceiverFlowBodyRoots(new Dictionary<EntityKey, ManagedMethodBody>());
        Assert.Throws<ArgumentNullException>(() => roots.Generated(null!));
        Assert.Throws<ArgumentNullException>(() => roots.StaticConstructors(null!));
    }

    private static string[] FirstTime(IEnumerable<MethodInstanceModel> roots, HashSet<string> given) =>
        [.. roots.Select(static method => method.CanonicalName).Where(given.Add)];

    private static EntityKey Key(int token) => new(Fixture, 0x06000000 + token);

    // A method of a type of its own whose body returns 0.
    private static ManagedMethodBody Body(int token, string? name = null, bool isStatic = true,
        Func<MethodDefinitionModel, MethodDefinitionModel>? shape = null)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4);
        var definition = new MethodDefinitionModel(Key(token), new EntityKey(Fixture, 0x02000000 + token), name ?? $"M{token}",
            isStatic, signature, 1);
        if (shape is not null) definition = shape(definition);
        var method = new MethodInstanceModel(definition, CliTypeIdentity.Named(Fixture, "Fixture", $"Owner{token}", false), [],
            signature);
        var body = new CilMethodBody(definition, 1, [],
        [
            new CilInstruction(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            new CilInstruction(1, 2, CilOperation.Return, new CilOperand.None()),
        ])
        { MethodInstance = method };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        return new(method, new(graph, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
    }
}
