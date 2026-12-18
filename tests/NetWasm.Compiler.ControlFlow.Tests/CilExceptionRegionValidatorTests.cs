// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests;

public sealed class CilExceptionRegionValidatorTests
{
    [Fact]
    public void ConstructedCatchIdentitySatisfiesOnlyCatchClauses()
    {
        var identity = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(new AssemblyIdentity("catch-tests"), "Tests", "Failure`1", false),
            [CliTypeIdentity.Primitive("i4", CliValueKind.I4)]);
        var body = Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.Nop),
            I(1, CilOperation.Leave, new CilOperand.BranchTarget(4)),
            I(2, CilOperation.Pop),
            I(3, CilOperation.Leave, new CilOperand.BranchTarget(4)),
            I(4, CilOperation.Return)) with
        {
            ExceptionRegions =
            [
                new CilExceptionRegion(
                    CilExceptionRegionKind.Catch,
                    0,
                    2,
                    2,
                    2,
                    null,
                    null)
                {
                    CatchTypeIdentity = identity,
                },
            ],
        };

        CreateExceptionRegionValidator().Validate(body, body.Instructions[^1].NextOffset);

        AssertDiagnostic(
            () => CreateExceptionRegionValidator().Validate(
                body with
                {
                    ExceptionRegions = [body.ExceptionRegions[0] with
                    {
                        CatchTypeIdentity = null,
                    }],
                },
                body.Instructions[^1].NextOffset),
            "catch clause has invalid token or filter offset");
        AssertDiagnostic(
            () => CreateExceptionRegionValidator().Validate(
                body with
                {
                    ExceptionRegions = [body.ExceptionRegions[0] with { FilterOffset = 0 }],
                },
                body.Instructions[^1].NextOffset),
            "catch clause has invalid token or filter offset");
        AssertDiagnostic(
            () => CreateExceptionRegionValidator().Validate(
                body with
                {
                    ExceptionRegions = [body.ExceptionRegions[0] with
                    {
                        CatchType = TypeKey,
                        CatchTypeIdentity = null,
                        FilterOffset = 0,
                    }],
                },
                body.Instructions[^1].NextOffset),
            "catch clause has invalid token or filter offset");
        AssertDiagnostic(
            () => CreateExceptionRegionValidator().Validate(
                FinallyBody() with
                {
                    ExceptionRegions = [FinallyBody().ExceptionRegions[0] with
                    {
                        CatchTypeIdentity = identity,
                    }],
                },
                FinallyBody().Instructions[^1].NextOffset),
            "finally clause has a catch token or filter offset");
        AssertDiagnostic(
            () => CreateExceptionRegionValidator().Validate(
                body with
                {
                    ExceptionRegions = [body.ExceptionRegions[0] with
                    {
                        Kind = CilExceptionRegionKind.Filter,
                        FilterOffset = 0,
                    }],
                },
                body.Instructions[^1].NextOffset),
            "filter clause has invalid token or missing filter offset");
        AssertDiagnostic(
            () => CreateExceptionRegionValidator().Validate(
                body with
                {
                    ExceptionRegions = [body.ExceptionRegions[0] with
                    {
                        Kind = CilExceptionRegionKind.Filter,
                        CatchTypeIdentity = null,
                        FilterOffset = null,
                    }],
                },
                body.Instructions[^1].NextOffset),
            "filter clause has invalid token or missing filter offset");
    }

    [Fact]
    public void ValidatesRegionAwareTransfersAndCleanupTerminators()
    {
        var valid = FinallyBody();

        CreateExceptionRegionValidator().Validate(
            valid,
            valid.Instructions[^1].NextOffset);

        _ = CreateGraphBuilder().Build(valid);

        AssertDiagnostic(
            () => ControlFlowGraphBuilder.Build(valid with
            {
                Instructions = valid.Instructions.SetItem(
                    0,
                    I(0, CilOperation.Branch, new CilOperand.BranchTarget(2))),
            }),
            "crosses an exception-region boundary");
        AssertDiagnostic(
            () => ControlFlowGraphBuilder.Build(valid with
            {
                Instructions = valid.Instructions.SetItem(
                    2,
                    I(2, CilOperation.Leave, new CilOperand.BranchTarget(4))),
            }),
            "leave originates in");
        AssertDiagnostic(
            () => ControlFlowGraphBuilder.Build(valid with
            {
                Instructions = valid.Instructions.SetItem(
                    1,
                    I(1, CilOperation.Return)),
            }),
            "return exits a protected exception region");
    }

    // Only a lowered runtime-async method's suspension return (CilInstruction.Suspends) may leave a protected block,
    // running none of its handlers. An ordinary return there stays invalid, as does a suspension return in a handler.
    [Fact]
    public void OnlyASuspensionReturnLeavesAProtectedBlock()
    {
        var valid = FinallyBody();
        var suspends = valid with
        {
            Instructions = valid.Instructions.SetItem(1, I(1, CilOperation.Return) with { Suspends = true }),
        };

        CreateExceptionRegionValidator().Validate(suspends, suspends.Instructions[^1].NextOffset);
        _ = CreateGraphBuilder().Build(suspends);

        AssertDiagnostic(
            () => ControlFlowGraphBuilder.Build(valid with
            {
                Instructions = valid.Instructions.SetItem(1, I(1, CilOperation.Return)),
            }),
            "return exits a protected exception region");
        AssertDiagnostic(
            () => ControlFlowGraphBuilder.Build(valid with
            {
                Instructions = valid.Instructions.SetItem(2, I(2, CilOperation.Return) with { Suspends = true }),
            }),
            "return exits a protected exception region");
    }

    [Fact]
    public void RejectsRegionTerminatorsOutsideTheirRequiredHandler()
    {
        AssertDiagnostic(
            () => ControlFlowGraphBuilder.Build(Body(
                CliValueKind.Void,
                0,
                [],
                I(0, CilOperation.EndFinally))),
            "outside a finally or fault handler");
        AssertDiagnostic(
            () => ControlFlowGraphBuilder.Build(Body(
                CliValueKind.Void,
                0,
                [],
                I(0, CilOperation.Rethrow))),
            "outside a catch handler");
    }

    [Fact]
    public void FinallyMayTerminateByThrowingAReplacementException()
    {
        var body = FinallyBody();
        var throwing = body with
        {
            Instructions = body.Instructions.SetItem(
                3,
                I(3, CilOperation.Throw)),
        };

        _ = ControlFlowGraphBuilder.Build(throwing);
    }

    [Fact]
    public void LeaveMayExitANestedProtectedRegionWhileRemainingInsideFinally()
    {
        var body = Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.Nop),
            I(1, CilOperation.Leave, new CilOperand.BranchTarget(8)),
            I(2, CilOperation.Nop),
            I(3, CilOperation.Leave, new CilOperand.BranchTarget(7)),
            I(4, CilOperation.Pop),
            I(5, CilOperation.Leave, new CilOperand.BranchTarget(7)),
            I(6, CilOperation.Nop),
            I(7, CilOperation.EndFinally),
            I(8, CilOperation.Return)) with
        {
            ExceptionRegions =
            [
                new CilExceptionRegion(
                    CilExceptionRegionKind.Finally,
                    0,
                    2,
                    2,
                    6,
                    null,
                    null),
                new CilExceptionRegion(
                    CilExceptionRegionKind.Catch,
                    2,
                    2,
                    4,
                    2,
                    TypeKey,
                    null),
            ],
        };

        CreateExceptionRegionValidator().Validate(
            body,
            body.Instructions[^1].NextOffset);
    }

    // A leave in a method without regions exits nothing: it is a branch that empties the stack
    // (ECMA-335 III.3.46; issue 221's class).
    [Fact]
    public void AcceptsLeaveOutsideAnExceptionRegion() =>
        _ = ControlFlowGraphBuilder.Build(Body(
            CliValueKind.Void,
            0,
            [],
            I(0, CilOperation.Leave, new CilOperand.BranchTarget(1)),
            I(1, CilOperation.Return)));

    [Fact]
    public void ValidatesFaultCleanupAsAnExceptionZone()
    {
        var body = FinallyBody();
        var fault = body with
        {
            ExceptionRegions = [body.ExceptionRegions[0] with
            {
                Kind = CilExceptionRegionKind.Fault,
            }],
        };

        _ = CreateGraphBuilder().Build(fault);
    }

    // CoreCLR's JIT refuses a protected block within a filter, which is straight-line code to its endfilter: a try there
    // could end only by throwing, and a catch there only by throwing again.
    [Fact]
    public void ATryInsideAFilterIsRefused()
    {
        var body = Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.Nop),
            I(1, CilOperation.Leave, new CilOperand.BranchTarget(10)),
            I(2, CilOperation.Nop),
            I(3, CilOperation.LoadNull),
            I(4, CilOperation.Throw),
            I(5, CilOperation.Throw),
            I(6, CilOperation.LoadNull),
            I(7, CilOperation.EndFilter),
            I(8, CilOperation.Pop),
            I(9, CilOperation.Leave, new CilOperand.BranchTarget(10)),
            I(10, CilOperation.Return)) with
        {
            ExceptionRegions =
            [
                new CilExceptionRegion(CilExceptionRegionKind.Catch, 3, 2, 5, 1, Key(0x02000002), null),
                new CilExceptionRegion(CilExceptionRegionKind.Filter, 0, 2, 8, 2, null, 2),
            ],
        };

        AssertDiagnostic(
            () => CreateExceptionRegionValidator().Validate(body, body.Instructions[^1].NextOffset),
            "exception region appears within an exception filter");
    }

    [Fact]
    public void AHandlerInsideAFilterIsRefused()
    {
        var body = Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.Leave, new CilOperand.BranchTarget(8)),
            I(1, CilOperation.Leave, new CilOperand.BranchTarget(8)),
            I(2, CilOperation.Nop),
            I(3, CilOperation.Throw),
            I(4, CilOperation.LoadNull),
            I(5, CilOperation.EndFilter),
            I(6, CilOperation.Pop),
            I(7, CilOperation.Leave, new CilOperand.BranchTarget(8)),
            I(8, CilOperation.Return)) with
        {
            ExceptionRegions =
            [
                new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 1, 3, 1, Key(0x02000002), null),
                new CilExceptionRegion(CilExceptionRegionKind.Filter, 0, 2, 6, 2, null, 2),
            ],
        };

        AssertDiagnostic(
            () => CreateExceptionRegionValidator().Validate(body, body.Instructions[^1].NextOffset),
            "exception region appears within an exception filter");
    }

    [Fact]
    public void RejectsBranchesIntoFiltersAndUnknownExceptionKinds()
    {
        var filter = Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.Branch, new CilOperand.BranchTarget(2)),
            I(1, CilOperation.Nop),
            I(2, CilOperation.LoadNull),
            I(3, CilOperation.EndFilter),
            I(4, CilOperation.Pop),
            I(5, CilOperation.Leave, new CilOperand.BranchTarget(6)),
            I(6, CilOperation.Return)) with
        {
            ExceptionRegions =
            [new CilExceptionRegion(
                CilExceptionRegionKind.Filter,
                0,
                2,
                4,
                2,
                null,
                2)],
        };

        AssertDiagnostic(
            () => CreateExceptionRegionValidator().Validate(
                filter,
                filter.Instructions[^1].NextOffset),
            "branch enters an exception filter");

        var branchAfterFilter = filter with
        {
            Instructions = filter.Instructions.Add(
                I(7, CilOperation.Branch, new CilOperand.BranchTarget(2))).Add(
                I(8, CilOperation.Return)),
        };
        AssertDiagnostic(
            () => CreateExceptionRegionValidator().Validate(
                branchAfterFilter,
                branchAfterFilter.Instructions[^1].NextOffset),
            "branch enters an exception filter");

        var nestedFilter = Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.Nop),
            I(1, CilOperation.Nop),
            I(2, CilOperation.LoadNull),
            I(3, CilOperation.EndFilter),
            I(4, CilOperation.Pop),
            I(5, CilOperation.Leave, new CilOperand.BranchTarget(9)),
            I(6, CilOperation.Pop),
            I(7, CilOperation.Leave, new CilOperand.BranchTarget(9)),
            I(8, CilOperation.Branch, new CilOperand.BranchTarget(2)),
            I(9, CilOperation.Return)) with
        {
            ExceptionRegions =
            [
                new CilExceptionRegion(
                    CilExceptionRegionKind.Catch,
                    0,
                    6,
                    6,
                    2,
                    TypeKey,
                    null),
                new CilExceptionRegion(
                    CilExceptionRegionKind.Filter,
                    0,
                    2,
                    4,
                    2,
                    null,
                    2),
            ],
        };
        AssertDiagnostic(
            () => CreateExceptionRegionValidator().Validate(
                nestedFilter,
                nestedFilter.Instructions[^1].NextOffset),
            "branch enters an exception filter");

        var branchAfterFilterBoundary = filter with
        {
            Instructions = filter.Instructions.SetItem(0, I(0, CilOperation.Nop)).Add(
                I(7, CilOperation.Branch, new CilOperand.BranchTarget(0))).Add(
                I(8, CilOperation.Return)),
        };
        AssertDiagnostic(
            () => CreateExceptionRegionValidator().Validate(
                branchAfterFilterBoundary,
                branchAfterFilterBoundary.Instructions[^1].NextOffset),
            "branch crosses an exception-region boundary");

        var filterExitBeforeStart = filter with
        {
            Instructions = filter.Instructions
                .SetItem(0, I(0, CilOperation.Nop))
                .SetItem(
                2,
                I(2, CilOperation.Branch, new CilOperand.BranchTarget(0))),
        };
        AssertDiagnostic(
            () => CreateExceptionRegionValidator().Validate(
                filterExitBeforeStart,
                filterExitBeforeStart.Instructions[^1].NextOffset),
            "branch exits an exception filter");

        var filterExitAfterEnd = filterExitBeforeStart with
        {
            Instructions = filterExitBeforeStart.Instructions.SetItem(
                2,
                I(2, CilOperation.Branch, new CilOperand.BranchTarget(4))),
        };
        AssertDiagnostic(
            () => CreateExceptionRegionValidator().Validate(
                filterExitAfterEnd,
                filterExitAfterEnd.Instructions[^1].NextOffset),
            "branch exits an exception filter");

        var filterBranchWithinFilter = filterExitBeforeStart with
        {
            Instructions = filterExitBeforeStart.Instructions.SetItem(
                2,
                I(2, CilOperation.Branch, new CilOperand.BranchTarget(3))),
        };
        CreateExceptionRegionValidator().Validate(
            filterBranchWithinFilter,
            filterBranchWithinFilter.Instructions[^1].NextOffset);

        AssertDiagnostic(
            () => CreateExceptionRegionValidator().Validate(
                FinallyBody() with
                {
                    ExceptionRegions = [FinallyBody().ExceptionRegions[0] with
                    {
                        CatchType = TypeKey,
                    }],
                },
                FinallyBody().Instructions[^1].NextOffset),
            "finally clause has a");

        AssertDiagnostic(
            () => CreateExceptionRegionValidator().Validate(
                FinallyBody() with
                {
                    ExceptionRegions = [FinallyBody().ExceptionRegions[0] with
                    {
                        FilterOffset = 1,
                    }],
                },
                FinallyBody().Instructions[^1].NextOffset),
            "finally clause has a");

        var unknown = FinallyBody() with
        {
            ExceptionRegions = [FinallyBody().ExceptionRegions[0] with
            {
                Kind = (CilExceptionRegionKind)99,
            }],
        };
        AssertDiagnostic(
            () => CreateExceptionRegionValidator().Validate(
                unknown,
                unknown.Instructions[^1].NextOffset),
            "unknown exception region kind");
    }

    [Fact]
    public void RejectsBranchesBetweenSiblingExceptionZones()
    {
        var body = Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.Branch, new CilOperand.BranchTarget(6)),
            I(1, CilOperation.Nop),
            I(2, CilOperation.Pop),
            I(3, CilOperation.Leave, new CilOperand.BranchTarget(10)),
            I(4, CilOperation.Nop),
            I(5, CilOperation.Nop),
            I(6, CilOperation.Nop),
            I(7, CilOperation.Leave, new CilOperand.BranchTarget(10)),
            I(8, CilOperation.Pop),
            I(9, CilOperation.Leave, new CilOperand.BranchTarget(10)),
            I(10, CilOperation.Return)) with
        {
            ExceptionRegions =
            [
                new CilExceptionRegion(
                    CilExceptionRegionKind.Catch,
                    0,
                    2,
                    2,
                    2,
                    TypeKey,
                    null),
                new CilExceptionRegion(
                    CilExceptionRegionKind.Catch,
                    6,
                    2,
                    8,
                    2,
                    TypeKey,
                    null),
            ],
        };

        AssertDiagnostic(
            () => CreateExceptionRegionValidator().Validate(
                body,
                body.Instructions[^1].NextOffset),
            "branch crosses an exception-region boundary");
    }

    // Each handler-ending instruction belongs to its own kind of region, and a leave must
    // exit to a region that encloses it.
    [Theory]
    [InlineData(CilOperation.EndFilter, "endfilter appears outside an exception filter")]
    [InlineData(CilOperation.EndFinally, "endfinally appears outside a finally or fault handler")]
    [InlineData(CilOperation.Rethrow, "rethrow appears outside a catch handler")]
    public void AHandlerInstructionOutsideItsHandlerIsRefused(CilOperation operation, string message)
    {
        // Without regions, and in the try of a finally.
        var bare = Body(CliValueKind.Void, 0, [], I(0, operation), I(1, CilOperation.Return));
        var guarded = FinallyBody() with
        {
            Instructions = [I(0, operation), .. FinallyBody().Instructions.Skip(1)],
        };

        AssertDiagnostic(() => CreateExceptionRegionValidator().Validate(bare, bare.Instructions[^1].NextOffset), message);
        AssertDiagnostic(() => CreateExceptionRegionValidator().Validate(guarded, guarded.Instructions[^1].NextOffset), message);
    }

    // leave exits any number of enclosing blocks, none included (ECMA-335 III.3.46): outside every
    // region, or to another instruction of its own try, it is a branch that empties the stack.
    // It never enters a block (issue 221's class).
    [Fact]
    public void ALeaveExitsNoneOrMoreRegionsButEntersNone()
    {
        var outside = Body(CliValueKind.Void, 0, [], I(0, CilOperation.Leave, new CilOperand.BranchTarget(1)),
            I(1, CilOperation.Return));
        var within = FinallyBody() with
        {
            Instructions = [.. FinallyBody().Instructions.Select(instruction => instruction.Offset == 1
                ? instruction with { Operand = new CilOperand.BranchTarget(0) }
                : instruction)],
        };
        var entering = FinallyBody() with
        {
            Instructions = [.. FinallyBody().Instructions.Select(instruction =>
                instruction.Operation == CilOperation.Return
                    ? instruction with { Operation = CilOperation.Leave, Operand = new CilOperand.BranchTarget(0) }
                    : instruction)],
        };

        CreateExceptionRegionValidator().Validate(outside, outside.Instructions[^1].NextOffset);
        CreateExceptionRegionValidator().Validate(within, within.Instructions[^1].NextOffset);
        AssertDiagnostic(() => CreateExceptionRegionValidator().Validate(entering, entering.Instructions[^1].NextOffset),
            "leave target does not exit to an enclosing exception region");
    }

    // A branch to an offset no instruction starts at (invalid IL, which later checks report) is placed in the regions
    // around that offset by scanning them: outside every region it is a plain transfer, into a try it crosses the try's
    // boundary.
    [Fact]
    public void ABranchIntoTheMiddleOfAnInstructionIsPlacedByTheRegionsAroundIt()
    {
        // A region elsewhere, so the transfers are checked at all.
        var outside = Body(CliValueKind.Void, 0, [],
            I(0, CilOperation.Leave, new CilOperand.BranchTarget(3)),
            I(1, CilOperation.Nop),
            I(2, CilOperation.EndFinally),
            new CilInstruction(3, 5, CilOperation.Nop, new CilOperand.None()),
            I(5, CilOperation.Branch, new CilOperand.BranchTarget(4)),
            I(6, CilOperation.Return)) with
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 1, 1, 2, null, null)],
        };
        CreateExceptionRegionValidator().Validate(outside, outside.Instructions[^1].NextOffset);

        var intoTry = Body(CliValueKind.Void, 0, [],
            new CilInstruction(0, 2, CilOperation.Nop, new CilOperand.None()),
            I(2, CilOperation.Leave, new CilOperand.BranchTarget(6)),
            I(3, CilOperation.Nop),
            I(4, CilOperation.EndFinally),
            I(5, CilOperation.Branch, new CilOperand.BranchTarget(1)),
            I(6, CilOperation.Return)) with
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 3, 3, 2, null, null)],
        };
        AssertDiagnostic(
            () => CreateExceptionRegionValidator().Validate(intoTry, intoTry.Instructions[^1].NextOffset),
            "branch crosses an exception-region boundary without leave");
    }

    // Tries that overlap without nesting: the graph still reaches each handler from the blocks its try holds, found by
    // testing every region at each block.
    [Fact]
    public void TriesThatOverlapWithoutNestingStillReachTheirHandlers()
    {
        // A finally around 0-1 and a filtered catch around 1-2: neither holds the other.
        var body = Body(CliValueKind.Void, 0, [],
            I(0, CilOperation.Nop),
            I(1, CilOperation.Nop),
            I(2, CilOperation.Leave, new CilOperand.BranchTarget(9)),
            I(3, CilOperation.Nop),
            I(4, CilOperation.EndFinally),
            I(5, CilOperation.Nop),
            I(6, CilOperation.EndFilter),
            I(7, CilOperation.Nop),
            I(8, CilOperation.Leave, new CilOperand.BranchTarget(9)),
            I(9, CilOperation.Return)) with
        {
            ExceptionRegions =
            [
                new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 2, 3, 2, null, null),
                new CilExceptionRegion(CilExceptionRegionKind.Filter, 1, 2, 7, 2, null, 5),
            ],
        };

        var graph = CreateGraphBuilder().Build(body);

        foreach (var start in new[] { 3, 5, 7 })
        {
            Assert.Contains(graph.Blocks, block => block.StartOffset == start && graph.ReachableBlocks.Contains(block.Index));
        }
    }

    private static CilMethodBody FinallyBody() => Body(
        CliValueKind.Void,
        0,
        [],
        I(0, CilOperation.Nop),
        I(1, CilOperation.Leave, new CilOperand.BranchTarget(4)),
        I(2, CilOperation.Nop),
        I(3, CilOperation.EndFinally),
        I(4, CilOperation.Return)) with
    {
        ExceptionRegions =
        [
            new CilExceptionRegion(
                CilExceptionRegionKind.Finally,
                0,
                2,
                2,
                2,
                null,
                null),
        ],
    };
}
