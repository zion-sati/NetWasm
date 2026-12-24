// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TryReentries;
using static NetWasm.Compiler.Metadata.Tests.TryReentries.TryReentryFixtures;

namespace NetWasm.Compiler.Metadata.Tests.TryReentries;

public sealed class TryEntryPointBuilderTests
{
    private readonly FakeTransfers _transfers = new();

    [Fact]
    public void ATryEnteredOnlyByBranchesHasANop()
    {
        Assert.Equal([new LoweredInstruction(CilOperation.Nop, new CilOperand.None())],
            new TryEntryPointBuilder(_transfers).Build(Inner, NestedPlan(), NestedPlacement()));
        Assert.Empty(_transfers.Asked);
    }

    // Each number has a test and a case that resets the local; 0 goes on at the try's first instruction. The transfers
    // are from the try itself.
    [Fact]
    public void AReenteredTryDispatchesOnItsLocal()
    {
        var plan = ReenteringPlan() with { Targets = new Dictionary<ExceptionZone, int[]> { [Reentered] = [2, 3] } };

        var entry = new TryEntryPointBuilder(_transfers).Build(Reentered, plan, ReenteringPlacement());

        var local = new CilOperand.Index(3);
        Assert.Equal(
        [
            new(CilOperation.Nop, new CilOperand.None()),
            new(CilOperation.LoadLocal, local),
            new(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            new(CilOperation.BranchIfEqual, new CilOperand.BranchTarget(9)),
            new(CilOperation.LoadLocal, local),
            new(CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            new(CilOperation.BranchIfEqual, new CilOperand.BranchTarget(12)),
            new(CilOperation.Branch, new CilOperand.BranchTarget(101)),
            new(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            new(CilOperation.StoreLocal, local),
            new(CilOperation.Branch, new CilOperand.BranchTarget(102)),
            new(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            new(CilOperation.StoreLocal, local),
            new LoweredInstruction(CilOperation.Branch, new CilOperand.BranchTarget(103)),
        ], entry);
        Assert.Equal([(Reentered.Range, 1), (Reentered.Range, 2), (Reentered.Range, 3)], _transfers.Asked);
    }

    private sealed class FakeTransfers : ITryTransferTargetResolver
    {
        public List<(CodeRange Source, int Target)> Asked { get; } = [];

        public int Resolve(TryEntryPlan plan, TryEntryPlacement placement, CodeRange source, int target)
        {
            Asked.Add((source, target));
            return 100 + target;
        }
    }
}
