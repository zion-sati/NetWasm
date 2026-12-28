// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

public sealed class ManagedMethodOptimizationPipelineTests
{
    // The passes after inlining get what the rounds give, once the constant queries left have answered.
    [Fact]
    public void ConstantQueriesLeftAnswerAfterTheRounds()
    {
        var method = ValidationTestData.ManagedMethodBody();
        var inlined = method.Body with { MaxStack = method.Body.MaxStack + 3 };
        var answered = method.Body with { MaxStack = method.Body.MaxStack + 5 };
        var canonical = method.Body with { MaxStack = method.Body.MaxStack + 7 };
        var rounds = new FixedRounds(inlined);

        var result = Pipeline(rounds, new Folding(inlined, answered), new Canonicalizer(answered, canonical)).Optimize(method);

        Assert.Same(canonical, result);
        Assert.Same(method, rounds.Received);
    }

    [Fact]
    public void AMethodIsRequired() =>
        Assert.Throws<ArgumentNullException>(() => Pipeline(new FixedRounds(null!), new Folding(null, null), new Canonicalizer(null, null)).Optimize(null!));

    // Each capability alone missing.
    [Fact]
    public void EveryCapabilityIsRequired()
    {
        var constructor = Assert.Single(typeof(ManagedMethodOptimizationPipeline).GetConstructors(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic));
        var parameters = constructor.GetParameters();
        object[] fakes = [new FixedRounds(null!), new Folding(null, null), new Canonicalizer(null, null), new IdentityArrayBounds()];
        var given = parameters.Select(parameter => fakes.First(parameter.ParameterType.IsInstanceOfType)).ToArray();

        Assert.All(Enumerable.Range(0, parameters.Length), missing =>
        {
            object?[] arguments = [.. given];
            arguments[missing] = null;
            var thrown = Assert.Throws<TargetInvocationException>(() => constructor.Invoke(arguments));
            Assert.Equal(parameters[missing].Name, Assert.IsType<ArgumentNullException>(thrown.InnerException).ParamName);
        });
    }

    // A pipeline whose other passes leave the body as it is.
    private static ManagedMethodOptimizationPipeline Pipeline(
        IInliningRounds rounds, IMethodSpecializer unknownConstants, ISimpleValueTypeAccessorCanonicalizer accessors)
    {
        var identity = new IdentityArrayBounds();
        var none = new Folding(null, null);
        return new(
            rounds, unknownConstants, accessors, identity, identity, identity, identity, none, identity, identity, identity, identity, identity, identity, identity, identity, identity, identity, identity, identity, identity, identity, identity, identity, identity, identity, identity, identity, identity, identity, identity, identity, identity, identity, identity, identity, none, identity, identity, identity, identity, identity, identity);
    }

    private sealed class IdentityArrayBounds : IArrayBoundsCheckEliminator, IArrayLoopUnroller, IArrayAddressInductionRewriter, IRepeatedArrayAccessEliminator,
        IRvaSpanLocalEliminator, ILocalAddressDereferenceFolder, IIdempotentLoopCollapser, IArrayLoopIdiomRewriter,
        IElementwiseLoopVectorizer, ILoopStoreForwarder, IConditionalStoreMerger, IFieldLoadReuser, IQuotientReuser, IIntegerCheckEliminator,
        IBeforeFieldInitEntryInitializer, IInitializedStaticAccessProver, IDeadLoopEliminator, IEmptyFinallyRemover, IFinallyCloner, IWalkLoopUnroller, IConstantTripLoopUnroller, ILoopInvariantExpressionHoister, IByRefLoopVersioner, IAddressInductionRewriter, IWholeLocalBlockCopyFolder, IRangeBranchRewriter,
        IStructLocalScalarReplacer, ILoopArgumentLocalizer, IBlockLocalSlotSharer, NetWasm.Compiler.Analysis.NullChecks.IByRefNullCheckEliminator, NetWasm.Compiler.Analysis.Allocations.INonEscapingAllocationReplacer,
        NetWasm.Compiler.Analysis.NullChecks.IObjectNullCheckEliminator, INextIndexLoopNormalizer, ILoopInvariantSlotVersioner,
        ISelfTailCallLooper, NetWasm.Compiler.Analysis.DeadValues.IDeadValueEliminator, IMethodRewriteRule
    {
        public CilMethodBody Rewrite(CilMethodBody body) => body;
    }

    private sealed class FixedRounds(CilMethodBody result) : IInliningRounds
    {
        public ManagedMethodBody? Received { get; private set; }

        public CilMethodBody Inline(ManagedMethodBody method)
        {
            Received = method;
            return result;
        }
    }

    private sealed class Folding(CilMethodBody? expected, CilMethodBody? result) : IMethodSpecializer
    {
        public CilMethodBody Rewrite(CilMethodBody body) => ReferenceEquals(body, expected) ? result! : body;
    }

    private sealed class Canonicalizer(CilMethodBody? expected, CilMethodBody? result) : ISimpleValueTypeAccessorCanonicalizer
    {
        public CilMethodBody Canonicalize(CilMethodBody body) => ReferenceEquals(body, expected) ? result! : body;
    }
}
