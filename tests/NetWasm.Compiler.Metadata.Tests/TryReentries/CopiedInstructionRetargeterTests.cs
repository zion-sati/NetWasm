// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TryReentries;
using static NetWasm.Compiler.Metadata.Tests.TryReentries.TryReentryFixtures;

namespace NetWasm.Compiler.Metadata.Tests.TryReentries;

public sealed class CopiedInstructionRetargeterTests
{
    private readonly FakeTransfers _transfers = new();

    private LoweredInstruction Retarget(CilInstruction instruction) =>
        new CopiedInstructionRetargeter(_transfers).Retarget(instruction, ReenteringPlan(), ReenteringPlacement());

    [Fact]
    public void ABranchGoesWhereATransferFromItGoes()
    {
        Assert.Equal(new LoweredInstruction(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(101)),
            Retarget(At(6, CilOperation.BranchIfTrue, 1)));
        Assert.Equal([(new CodeRange(6, 7), 1)], _transfers.Asked);
    }

    [Fact]
    public void ALeaveGoesToTheInstructionItself()
    {
        Assert.Equal(new LoweredInstruction(CilOperation.Leave, new CilOperand.BranchTarget(9)), Retarget(At(6, CilOperation.Leave, 1)));
        Assert.Empty(_transfers.Asked);
    }

    [Fact]
    public void AnyOtherInstructionKeepsItsOperandAndItsCallSite() =>
        Assert.Equal(new LoweredInstruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(8), 9),
            Retarget(new CilInstruction(2, 3, CilOperation.LoadInt32, new CilOperand.ConstantI4(8)) { CallSite = 9 }));

    [Fact]
    public void AnInstructionIsRequired() => Assert.Throws<ArgumentNullException>("instruction", () => Retarget(null!));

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
