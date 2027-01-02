// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.DynamicCasts;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Constants;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.Constants.SoleAllocatedTypeFixtures;

namespace NetWasm.Compiler.Tests.Analysis.DynamicCasts;

// Only a program that allocates a class implementing IDynamicInterfaceCastable has its bodies rewritten, the helpers' own
// excepted.
public sealed class DynamicInterfaceCastableProgramReducerTests
{
    private static readonly CliTypeIdentity Castable = Named("Castable");
    private static readonly CliTypeIdentity Proxy = Named("Proxy");
    private static readonly EntityKey Helpers = new(Assembly, 0x02000009);

    [Fact]
    public void EachMethodIsRewrittenOnce()
    {
        var method = Trivial();
        var program = Allocating(Proxy, method) with
        {
            ConstructedMethods = new Dictionary<string, ManagedMethodBody> { [method.Method.CanonicalName] = method }.ToProgramDictionary(),
        };
        var rewriter = new Rewriter();

        var reduced = Assert.Single(Reducer(rewriter).Reduce(program, ReachabilityRoots.Empty));

        Assert.Equal(method.Method.CanonicalName, reduced.Key);
        Assert.Equal(99, reduced.Value.MaxStack);
        Assert.Equal([method], rewriter.Asked);
    }

    [Fact]
    public void AnUnchangedBodyIsNotPublished() =>
        Assert.Empty(Reducer(new Rewriter(changes: false)).Reduce(Allocating(Proxy, Trivial()), ReachabilityRoots.Empty));

    [Fact]
    public void AProgramWithoutSuchAnObjectIsLeftAlone()
    {
        AssertLeftAlone(Allocating(Named("Other"), Trivial()));
        AssertLeftAlone(Allocating(CliTypeIdentity.Named(Assembly, "Fixture", "Proxy", true), Trivial()));
    }

    // An edited method is a program with the types of the whole one.
    [Fact]
    public void TheTypesAreLookedThroughOnlyForAMethodThatHasAUse()
    {
        var relationships = new Counted(new PairsAssignable([(Proxy, Castable)]));
        var rewriter = new Rewriter();
        var program = Allocating(Proxy, Trivial());

        Assert.Empty(new DynamicInterfaceCastableProgramReducer(relationships, new Names(), new Uses(false), rewriter, Castable).Reduce(program, ReachabilityRoots.Empty));
        Assert.Equal(0, relationships.Asked);
        Assert.Empty(rewriter.Asked);
        Assert.Single(new DynamicInterfaceCastableProgramReducer(relationships, new Names(), new Uses(true), rewriter, Castable).Reduce(program, ReachabilityRoots.Empty));
        Assert.Equal(1, relationships.Asked);
    }

    [Fact]
    public void AHelperIsLeftAloneAndABodyThatCallsOneIsNot()
    {
        var helper = Method(2) with { Definition = Method(2).Definition with { DeclaringType = Helpers } };
        AssertLeftAlone(Allocating(Proxy, Managed(helper, Instruction(0, CilOperation.Return))));
        Assert.Single(Reducer(new()).Reduce(Allocating(Proxy, Calling(new CilOperand.MethodInstance(helper))), ReachabilityRoots.Empty));
    }

    [Fact]
    public void RejectsMissingInput()
    {
        Assert.Throws<ArgumentNullException>(() => Reducer(new()).Reduce(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>(() => Reducer(new()).Reduce(Allocating(Proxy, Trivial()), null!));
    }

    private static ManagedMethodBody Calling(CilOperand called) =>
        Managed(1, Instruction(0, CilOperation.Call, called), Instruction(1, CilOperation.Return));

    private static ReachableProgram Allocating(CliTypeIdentity type, ManagedMethodBody method) =>
        Program(method) with { AllocatedTypes = [type] };

    private static void AssertLeftAlone(ReachableProgram program)
    {
        var rewriter = new Rewriter();
        Assert.Empty(Reducer(rewriter).Reduce(program, ReachabilityRoots.Empty));
        Assert.Empty(rewriter.Asked);
    }

    private static DynamicInterfaceCastableProgramReducer Reducer(Rewriter rewriter) =>
        new(new PairsAssignable([(Proxy, Castable)]), new Names(), new Uses(true), rewriter, Castable);

    private sealed class Uses(bool has) : IDynamicCastUseDetector
    {
        public bool Detect(ManagedMethodBody method) => has;
    }

    private sealed class Counted(ITypeRelationshipClassifier relationships) : ITypeRelationshipClassifier
    {
        public int Asked { get; private set; }

        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target)
        {
            Asked++;
            return relationships.Classify(candidate, target);
        }
    }

    private sealed class Rewriter(bool changes = true) : IDynamicCastBodyRewriter
    {
        public List<ManagedMethodBody> Asked { get; } = [];

        public CilMethodBody Rewrite(ManagedMethodBody method)
        {
            Asked.Add(method);
            return changes ? method.Body with { MaxStack = 99 } : method.Body;
        }
    }

    private sealed class Names : ISymbolFormatter
    {
        public string Format(EntityKey key) => key == Helpers ? DynamicCastHelperResolver.HelpersType : "Fixture.Helpers";

        public string Format(MethodDefinitionModel method) => method.Name;
    }
}
