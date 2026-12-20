// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class SoleAllocatedTypeProgramReducerTests
{
    private static readonly CliTypeIdentity Sole = CliTypeIdentity.Named(Assembly, "Fixture", "Sole", false);

    // GetType of an argument whose static type admits one allocated type names that type, and a comparison with
    // typeof(that type) right after it is the constant true; a comparison a branch enters part way, from a path that may
    // compare another type, stays.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AComparisonABranchEntersPartWayStays(bool entered)
    {
        var method = Method();
        var body = new CilMethodBody(method.Definition, 4, [],
        [
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.GetObjectType),
            Instruction(2, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Sole)),
            Instruction(3, CilOperation.MaterializeType),
            Instruction(4, CilOperation.CompareEqual),
            Instruction(5, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(entered ? 3 : 6)),
            Instruction(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(7, CilOperation.Return),
        ])
        { MethodInstance = method };
        var managed = new ManagedMethodBody(method, new(new ControlFlowGraphBuilderFactory().Create().Build(body),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
        var reducer = AsReducer(new SoleAllocatedTypeProgramReducer(new Compatible(), new Unbounded(), new Unchanged()));

        var result = reducer.Reduce(ConstantArgumentProgramReducerTests.Program(managed) with { AllocatedTypes = [Sole] }, ReachabilityRoots.Empty);

        var instructions = Assert.Single(result).Value.Instructions;
        Assert.Equal(new CilOperand.ExactType(Sole), instructions[1].Operand);
        Assert.Equal(entered ? CilOperation.CompareEqual : CilOperation.LoadInt32, instructions[4].Operation);
        if (!entered) Assert.Equal(new CilOperand.ConstantI4(1), instructions[4].Operand);
    }

    // An inlined equality of two types (a helper's `a == b`) compares them through its two parameters' temporaries, each
    // stored and read only there: that comparison is answered too, its temporaries' stores and loads gone.
    [Fact]
    public void AComparisonThroughAnInlinedEqualitysTemporariesIsTheConstant()
    {
        var method = Method();
        var body = new CilMethodBody(method.Definition, 4, [CliValueKind.ManagedReference, CliValueKind.ManagedReference],
        [
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.GetObjectType),
            Instruction(2, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Sole)),
            Instruction(3, CilOperation.MaterializeType),
            Instruction(4, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(5, CilOperation.StoreLocal, new CilOperand.Index(1)),
            Instruction(6, CilOperation.LoadLocal, new CilOperand.Index(1)),
            Instruction(7, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(8, CilOperation.CompareEqual),
            Instruction(9, CilOperation.Return),
        ])
        { MethodInstance = method };
        var managed = new ManagedMethodBody(method, new(new ControlFlowGraphBuilderFactory().Create().Build(body),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
        var reducer = AsReducer(new SoleAllocatedTypeProgramReducer(new Compatible(), new Unbounded(), new Unchanged()));

        var result = reducer.Reduce(ConstantArgumentProgramReducerTests.Program(managed) with { AllocatedTypes = [Sole] }, ReachabilityRoots.Empty);

        var instructions = Assert.Single(result).Value.Instructions;
        Assert.Equal(new CilOperand.ExactType(Sole), instructions[1].Operand);
        Assert.Equal(
            [CilOperation.Pop, CilOperation.Nop, CilOperation.Nop, CilOperation.Nop, CilOperation.Nop, CilOperation.Nop, CilOperation.LoadInt32],
            instructions[2..9].Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(1), instructions[8].Operand);
    }

    // More static types than OrderedParallel answers in turn, so they are answered side by side: each method's GetType
    // names its own type's sole allocated type, and a type two allocated types are assignable to keeps its lookup.
    [Fact]
    public void ManyStaticTypesAreEachAnsweredForTheirOwnSites()
    {
        const int Count = 80;
        var methods = ImmutableDictionary.CreateBuilder<EntityKey, ManagedMethodBody>();
        var allocated = new List<CliTypeIdentity>();
        var assignable = new HashSet<(CliTypeIdentity, CliTypeIdentity)>();
        for (var index = 0; index < Count; index++)
        {
            var method = Method(index + 1);
            var body = new CilMethodBody(method.Definition, 4, [],
            [
                Instruction(0, CilOperation.LoadLocal, new CilOperand.Index(0)),
                Instruction(1, CilOperation.GetObjectType),
                Instruction(2, CilOperation.Pop),
                Instruction(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
                Instruction(4, CilOperation.Return),
            ])
            {
                MethodInstance = method,
                LocalSignatureTypes = [Named($"Static{index}")],
            };
            methods.Add(method.Definition.Key, new ManagedMethodBody(method, new(
                new ControlFlowGraphBuilderFactory().Create().Build(body),
                ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
                ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty)));
            allocated.Add(Named($"Derived{index}"));
            assignable.Add((Named($"Derived{index}"), Named($"Static{index}")));
            if (index % 5 != 0) continue;
            allocated.Add(Named($"Other{index}"));
            assignable.Add((Named($"Other{index}"), Named($"Static{index}")));
        }
        var program = ConstantArgumentProgramReducerTests.Program(methods.Values.First()) with
        {
            Methods = methods.ToImmutable().ToProgramDictionary(),
            AllocatedTypes = [.. allocated],
        };

        var result = new SoleAllocatedTypeProgramReducer(new Assignable(assignable), new Unbounded(),
            new Unchanged()).Reduce(program, ReachabilityRoots.Empty);

        Assert.Equal(Count - Count / 5, result.Count);
        for (var index = 0; index < Count; index++)
        {
            var name = methods.Values.Single(body => body.Method.Definition.Key.MetadataToken == 0x06000000 + index + 1)
                .Method.CanonicalName;
            if (index % 5 == 0)
            {
                Assert.False(result.ContainsKey(name));
                continue;
            }
            Assert.Equal(new CilOperand.ExactType(Named($"Derived{index}")), result[name].Instructions[1].Operand);
        }
    }

    // Only the allocated types filed under the static type's relationship key are classified: one the classifier would
    // admit but whose keys do not reach the static type's is never assignable to it, so the type filed there is sole.
    [Fact]
    public void OnlyTheAllocatedTypesTheStaticTypesKeyAdmitsAreClassified()
    {
        var method = Method();
        var body = new CilMethodBody(method.Definition, 4, [],
        [
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.GetObjectType),
            Instruction(2, CilOperation.Pop),
            Instruction(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(4, CilOperation.Return),
        ])
        { MethodInstance = method };
        var managed = new ManagedMethodBody(method, new(new ControlFlowGraphBuilderFactory().Create().Build(body),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
        var other = Named("Other");
        var keys = new KeyedByName(new()
        {
            [Sole] = new("sole", new HashSet<string> { "sole", "static" }, false),
            [other] = new("other", new HashSet<string> { "other" }, false),
        });

        var result = new SoleAllocatedTypeProgramReducer(new Compatible(), keys, new Unchanged()).Reduce(
            ConstantArgumentProgramReducerTests.Program(managed) with { AllocatedTypes = [other, Sole] }, ReachabilityRoots.Empty);

        Assert.Equal(new CilOperand.ExactType(Sole), Assert.Single(result).Value.Instructions[1].Operand);
    }

    private static CliTypeIdentity Named(string name) => CliTypeIdentity.Named(Assembly, "Fixture", name, false);

    private static IReachableProgramReducer AsReducer(IReachableProgramReducer reducer) => reducer;

    private sealed class Compatible : ITypeRelationshipClassifier
    {
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) =>
            new(TypeRelationshipCharacteristics.Hierarchy);
    }

    // The named candidates are assignable to their targets, and nothing else is.
    private sealed class Assignable(HashSet<(CliTypeIdentity Candidate, CliTypeIdentity Target)> pairs) : ITypeRelationshipClassifier
    {
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) =>
            new(pairs.Contains((candidate, target)) ? TypeRelationshipCharacteristics.Hierarchy : TypeRelationshipCharacteristics.None);
    }

    // Every type's keys are unknown, so every allocated type is classified.
    private sealed class Unbounded : ITypeRelationshipKeyResolver
    {
        public TypeRelationshipKeys Resolve(CliTypeIdentity type) => new(type.CanonicalName, new HashSet<string>(), true);
    }

    // The listed types' keys; any other type is the static type, keyed "static".
    private sealed class KeyedByName(Dictionary<CliTypeIdentity, TypeRelationshipKeys> keys) : ITypeRelationshipKeyResolver
    {
        public TypeRelationshipKeys Resolve(CliTypeIdentity type) =>
            keys.GetValueOrDefault(type) ?? new("static", new HashSet<string> { "static" }, false);
    }

    private sealed class Unchanged : IMethodSpecializer
    {
        public CilMethodBody Rewrite(CilMethodBody body) => body;
    }
}
