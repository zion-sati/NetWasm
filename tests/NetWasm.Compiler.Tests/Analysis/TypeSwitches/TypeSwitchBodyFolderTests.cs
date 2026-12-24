// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

// A body's closed comparisons are rewritten, the proofs carried, the code they guarded erased and the body validated again,
// over fakes of the rewrite and the proofs.
public sealed class TypeSwitchBodyFolderTests
{
    private static readonly CliTypeIdentity X = Named("X");

    private readonly Rewrites _rewrites = new();
    private readonly Proofs _proofs = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var stacks = Stacks();

        Assert.Throws<ArgumentNullException>(() => new TypeSwitchBodyFolder(null!, stacks, _rewrites, _proofs, new UnreachableCodeEraser(new UnreachableInstructionEraser())));
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchBodyFolder(graphs, null!, _rewrites, _proofs, new UnreachableCodeEraser(new UnreachableInstructionEraser())));
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchBodyFolder(graphs, stacks, null!, _proofs, new UnreachableCodeEraser(new UnreachableInstructionEraser())));
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchBodyFolder(graphs, stacks, _rewrites, null!, new UnreachableCodeEraser(new UnreachableInstructionEraser())));
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchBodyFolder(graphs, stacks, _rewrites, _proofs, null!));
        Assert.Throws<ArgumentNullException>(() => Folder().Fold(null!, []));
        Assert.Throws<ArgumentNullException>(() => Folder().Fold(Managed(Straight()), null!));
    }

    [Fact]
    public void TheRewrittenBodyWithItsProofsCarriedIsTheFoldedBody()
    {
        var managed = Managed(Straight());
        var closed = new[] { Closed() };
        _rewrites.Result = managed.Body with { MaxStack = 9 };
        _proofs.Marker = 11;

        var folded = Folder().Fold(managed, closed);

        Assert.Same(managed.Method, folded.Method);
        Assert.Same(managed, _rewrites.Managed);
        Assert.Same(closed, _rewrites.Closed);
        Assert.Same(managed.Body, _proofs.Source);
        Assert.Same(_rewrites.Result, _proofs.Rewritten);
        Assert.Equal(11, folded.Body.MaxStack);
        Assert.Equal([CilOperation.LoadInt32, CilOperation.Return], folded.Body.Instructions.Select(instruction => instruction.Operation));
    }

    [Fact]
    public void TheCodeTheRewriteLeavesUnreachableIsErasedInPlace()
    {
        // The rewrite jumps over two instructions the answer made dead.
        var managed = Managed(Straight());
        _rewrites.Result = managed.Body with
        {
            Instructions =
            [
                Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                Instruction(1, CilOperation.Branch, new CilOperand.BranchTarget(4)),
                Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(9)),
                Instruction(3, CilOperation.Pop),
                Instruction(4, CilOperation.Return),
            ],
        };

        var folded = Folder().Fold(managed, [Closed()]);

        Assert.Equal(Enumerable.Range(0, 5), folded.Body.Instructions.Select(instruction => instruction.Offset));
        Assert.Equal([CilOperation.LoadInt32, CilOperation.Branch, CilOperation.Nop, CilOperation.Nop, CilOperation.Return],
            folded.Body.Instructions.Select(instruction => instruction.Operation));
    }

    private TypeSwitchBodyFolder Folder() => new(new ControlFlowGraphBuilderFactory().Create(), Stacks(), _rewrites, _proofs, new UnreachableCodeEraser(new UnreachableInstructionEraser()));

    private static TypeSwitchGroup Closed() => new(new TypeComparisonSite(X, [], []), -1, Facts(), [], []);

    private static CilMethodBody Straight() => Body(
        Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
        Instruction(1, CilOperation.Return));

    private static ManagedMethodBody Managed(CilMethodBody body) =>
        TypeSwitchFoldTestSupport.Managed(Method("Fixture.Owner", "Resolve1", 1), body);

    private sealed class Rewrites : ITypeComparisonRewriter
    {
        public CilMethodBody Result { get; set; } = Straight();

        public ManagedMethodBody? Managed { get; private set; }

        public IReadOnlyList<TypeSwitchGroup>? Closed { get; private set; }

        public CilMethodBody Rewrite(ManagedMethodBody managed, IReadOnlyList<TypeSwitchGroup> closed)
        {
            Managed = managed;
            Closed = closed;
            return Result;
        }
    }

    // Stamps the body it returns, so the test can tell it was the carrier's result that was folded.
    private sealed class Proofs : IBodyProofCarrier
    {
        public int Marker { get; set; }

        public CilMethodBody? Source { get; private set; }

        public CilMethodBody? Rewritten { get; private set; }

        public CilMethodBody Carry(CilMethodBody source, CilMethodBody rewritten)
        {
            Source = source;
            Rewritten = rewritten;
            return Marker == 0 ? rewritten : rewritten with { MaxStack = Marker };
        }
    }
}
