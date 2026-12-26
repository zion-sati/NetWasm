// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReachableMethods;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ReachableMethods.ReachableFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ReachableMethods;

// The body an analysis starts from: the method's own, folded by the specializer, or the one a reduction rewrote, which loses its
// first optimization's proofs when it is optimized again.
public sealed class StartingBodyReaderTests
{
    private readonly Reader _bodies = new(Straight(2));
    private readonly Specializer _specializer = new();
    private readonly Reoptimization _reoptimization = new();

    [Fact]
    public void AMethodsOwnBodyIsReadForTheMethodAndSpecialized()
    {
        var starting = Create().Read(new(Method));

        Assert.Same(Method, _bodies.Method);
        Assert.Same(Method, _specializer.Received!.MethodInstance);
        Assert.Same(_specializer.Result, starting.Body);
        Assert.False(starting.OptimizedAgain);
        Assert.Null(_reoptimization.Asked);
    }

    [Fact]
    public void ARewrittenBodyIsTakenAsItIsWhenNothingAsksForAnotherOptimization()
    {
        var rewritten = Straight(3);

        var starting = Create().Read(new ReachableMethodRequest(Method) { RewrittenBody = rewritten });

        Assert.Same(rewritten, starting.Body);
        Assert.False(starting.OptimizedAgain);
        Assert.Same(rewritten, _reoptimization.Asked);
        Assert.Null(_bodies.Method);
        Assert.Null(_specializer.Received);
    }

    [Fact]
    public void ARewrittenBodyOptimizedAgainLosesTheProofsOfItsFirstOptimization()
    {
        ImmutableArray<CilInstruction> instructions = [At(0, CilOperation.Return)];
        var rewritten = Body(instructions[0]) with
        {
            ArrayBoundsProof = new(instructions, [], [], [0]),
            IntegerCheckProof = new(instructions, [0], []),
            ArrayStoreProof = new(instructions, [0]),
        };
        _reoptimization.Result = true;

        var starting = Create().Read(new ReachableMethodRequest(Method) { RewrittenBody = rewritten });

        Assert.True(starting.OptimizedAgain);
        Assert.True(starting.Body is { ArrayBoundsProof: null, IntegerCheckProof: null, ArrayStoreProof: null });
        Assert.Equal(rewritten.Instructions, starting.Body.Instructions);
    }

    // The compile that settled on it optimized it as often as it needed.
    [Fact]
    public void ASettledBodyIsNotOptimizedAgain()
    {
        var settled = Straight(3);
        _reoptimization.Result = true;

        var starting = Create().Read(new ReachableMethodRequest(Method) { RewrittenBody = settled, IsSettled = true });

        Assert.Same(settled, starting.Body);
        Assert.False(starting.OptimizedAgain);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        Assert.Throws<ArgumentNullException>(() => new StartingBodyReader(null!, _specializer, _reoptimization));
        Assert.Throws<ArgumentNullException>(() => new StartingBodyReader(_bodies, null!, _reoptimization));
        Assert.Throws<ArgumentNullException>(() => new StartingBodyReader(_bodies, _specializer, null!));
        Assert.Throws<ArgumentNullException>(() => Create().Read(null!));
    }

    private StartingBodyReader Create() => new(_bodies, _specializer, _reoptimization);

    private sealed class Reader(CilMethodBody body) : IMethodBodyReader
    {
        public MethodInstanceModel? Method { get; private set; }

        public CilMethodBody ReadMethodBody(MethodDefinitionModel method) => throw new InvalidOperationException();

        public CilMethodBody ReadMethodBody(MethodInstanceModel method)
        {
            Method = method;
            return body;
        }
    }

    private sealed class Specializer : IMethodSpecializer
    {
        public CilMethodBody? Received { get; private set; }

        public CilMethodBody? Result { get; private set; }

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Received = body;
            return Result = body with { MaxStack = body.MaxStack + 1 };
        }
    }

    private sealed class Reoptimization : IReoptimizationClassifier
    {
        public bool Result { get; set; }

        public CilMethodBody? Asked { get; private set; }

        public bool Needs(CilMethodBody body)
        {
            Asked = body;
            return Result;
        }
    }
}
