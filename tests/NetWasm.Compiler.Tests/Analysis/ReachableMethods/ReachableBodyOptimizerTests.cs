// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ReachableMethods;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ReachableMethods.ReachableFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ReachableMethods;

// The body an analysis starts from, validated, goes through the managed optimizer or only has its proofs found again, and
// what only unreachable code names is erased; each body that differs is validated again.
public sealed class ReachableBodyOptimizerTests
{
    private readonly Validator _bodies = new();
    private readonly Optimizer _optimizer = new();
    private readonly Proofs _proofs = new();

    [Fact]
    public void AnUnchangedBodyIsValidatedOnceAndOptimized()
    {
        var starting = new StartingBody(Straight(3), false);

        var optimized = Create().Optimize(new(Method), starting);

        Assert.Equal([starting.Body], _bodies.Bodies);
        Assert.Same(_bodies.Results[0], optimized.Original);
        Assert.Same(optimized.Original, optimized.Final);
        Assert.True(optimized.Unoptimized);
        Assert.Same(optimized.Original, _optimizer.Received);
        Assert.Null(_proofs.Received);
    }

    [Fact]
    public void ABodyTheOptimizerChangesIsValidatedAgain()
    {
        var starting = new StartingBody(Straight(3), false);
        _optimizer.Changes = true;

        var optimized = Create().Optimize(new(Method), starting);

        Assert.Equal(2, _bodies.Bodies.Count);
        Assert.Same(starting.Body, _bodies.Bodies[0]);
        Assert.Same(_optimizer.Result, _bodies.Bodies[1]);
        Assert.Same(_bodies.Results[0], optimized.Original);
        Assert.Same(_bodies.Results[1], optimized.Final);
        Assert.False(optimized.Unoptimized);
    }

    [Fact]
    public void ARewrittenBodyOnlyHasItsProofsFoundAgain()
    {
        var starting = new StartingBody(Straight(3), false);

        var optimized = Create().Optimize(new ReachableMethodRequest(Method) { RewrittenBody = starting.Body }, starting);

        Assert.Same(starting.Body, _proofs.Received);
        Assert.Null(_optimizer.Received);
        Assert.True(optimized.Unoptimized);
    }

    [Fact]
    public void ARewrittenBodyThatChangesWhenItsProofsAreFoundIsValidatedAgain()
    {
        var starting = new StartingBody(Straight(3), false);
        _proofs.Changes = true;

        var optimized = Create().Optimize(new ReachableMethodRequest(Method) { RewrittenBody = starting.Body }, starting);

        Assert.Same(_proofs.Result, optimized.Final.Body);
        Assert.False(optimized.Unoptimized);
    }

    [Fact]
    public void ARewrittenBodyOptimizedAgainGoesThroughTheOptimizer()
    {
        var starting = new StartingBody(Straight(3), true);

        Create().Optimize(new ReachableMethodRequest(Method) { RewrittenBody = starting.Body }, starting);

        Assert.Same(_bodies.Results[0], _optimizer.Received);
        Assert.Null(_proofs.Received);
    }

    // The constant after the return is in no block anything reaches, and erasure makes it a nop.
    [Fact]
    public void ACodeNothingReachesIsErasedAndTheBodyValidatedAgain()
    {
        var starting = new StartingBody(Body(At(0, CilOperation.Return), At(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), At(2, CilOperation.Return)), false);

        var optimized = Create().Optimize(new(Method), starting);

        Assert.Equal(2, _bodies.Bodies.Count);
        Assert.Same(starting.Body, optimized.Original.Body);
        Assert.NotSame(starting.Body, optimized.Final.Body);
        Assert.Same(optimized.Final.Body, _bodies.Bodies[1]);
        Assert.True(optimized.Unoptimized);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var starting = new StartingBody(Straight(3), false);

        Assert.Throws<ArgumentNullException>(() => new ReachableBodyOptimizer(null!, _optimizer, _proofs, new UnreachableCodeEraser(new UnreachableInstructionEraser())));
        Assert.Throws<ArgumentNullException>(() => new ReachableBodyOptimizer(_bodies, null!, _proofs, new UnreachableCodeEraser(new UnreachableInstructionEraser())));
        Assert.Throws<ArgumentNullException>(() => new ReachableBodyOptimizer(_bodies, _optimizer, null!, new UnreachableCodeEraser(new UnreachableInstructionEraser())));
        Assert.Throws<ArgumentNullException>(() => new ReachableBodyOptimizer(_bodies, _optimizer, _proofs, null!));
        Assert.Throws<ArgumentNullException>(() => Create().Optimize(null!, starting));
        Assert.Throws<ArgumentNullException>(() => Create().Optimize(new(Method), null!));
    }

    private ReachableBodyOptimizer Create() => new(_bodies, _optimizer, _proofs, new UnreachableCodeEraser(new UnreachableInstructionEraser()));

    private sealed class Validator : IManagedBodyValidator
    {
        public List<CilMethodBody> Bodies { get; } = [];

        public List<ManagedMethodBody> Results { get; } = [];

        public ManagedMethodBody Validate(MethodInstanceModel method, CilMethodBody body)
        {
            Bodies.Add(body);
            var managed = Managed(body);
            Results.Add(managed);
            return managed;
        }
    }

    private sealed class Optimizer : IManagedMethodOptimizer
    {
        public bool Changes { get; set; }

        public ManagedMethodBody? Received { get; private set; }

        public CilMethodBody? Result { get; private set; }

        public CilMethodBody Optimize(ManagedMethodBody method)
        {
            Received = method;
            return Result = Changes ? method.Body with { MaxStack = method.Body.MaxStack + 1 } : method.Body;
        }
    }

    private sealed class Proofs : IMethodBodyProver
    {
        public bool Changes { get; set; }

        public CilMethodBody? Received { get; private set; }

        public CilMethodBody? Result { get; private set; }

        public CilMethodBody Prove(CilMethodBody body)
        {
            Received = body;
            return Result = Changes ? body with { MaxStack = body.MaxStack + 1 } : body;
        }
    }
}
