// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// Whether some path from the start reads a local before writing it; clearing a whole local through its address writes
// it. Bodies number their instructions in order, a branch naming its target's index.
public sealed class UnwrittenLocalReadDetectorTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Fixture", "Pair", true);
    private static readonly CliTypeIdentity Other = CliTypeIdentity.Named(Assembly, "Fixture", "Other", true);

    [Fact]
    public void ABodyWithoutLocalsReadsNone() =>
        Assert.False(new UnwrittenLocalReadDetector(new CilSlotLivenessAnalyzer(new SlotAccessReader())).Detects(Body([], Op(CilOperation.Return))));

    [Fact]
    public void ALocalReadBeforeAnyWriteIsDetected() =>
        Assert.True(new UnwrittenLocalReadDetector(new CilSlotLivenessAnalyzer(new SlotAccessReader())).Detects(Body([CliValueKind.I4],
            Local(CilOperation.LoadLocal, 0), Op(CilOperation.Pop), Op(CilOperation.Return))));

    [Fact]
    public void ALocalWrittenFirstOnEveryPathIsNot() =>
        Assert.False(new UnwrittenLocalReadDetector(new CilSlotLivenessAnalyzer(new SlotAccessReader())).Detects(Body([CliValueKind.I4],
            Int(0), Local(CilOperation.StoreLocal, 0), Local(CilOperation.LoadLocal, 0), Op(CilOperation.Pop), Op(CilOperation.Return))));

    // The branch skips the store: on that path the read finds the local unwritten.
    [Fact]
    public void ALocalWrittenOnOnePathOnlyIsDetected() =>
        Assert.True(new UnwrittenLocalReadDetector(new CilSlotLivenessAnalyzer(new SlotAccessReader())).Detects(Body([CliValueKind.I4],
            Local(CilOperation.LoadArgument, 0), Branch(CilOperation.BranchIfTrue, 4), Int(0), Local(CilOperation.StoreLocal, 0),
            Local(CilOperation.LoadLocal, 0), Op(CilOperation.Pop), Op(CilOperation.Return))));

    // ldloca then initobj of the local's own type clears it whole; of another type it does not.
    [Fact]
    public void ClearingTheWholeLocalWritesIt()
    {
        Assert.False(new UnwrittenLocalReadDetector(new CilSlotLivenessAnalyzer(new SlotAccessReader())).Detects(Cleared(Pair)));
        Assert.True(new UnwrittenLocalReadDetector(new CilSlotLivenessAnalyzer(new SlotAccessReader())).Detects(Cleared(Other)));
    }

    // An address taken for anything but clearing the whole local writes nothing.
    [Fact]
    public void AnAddressTakenForAnythingElseIsNotAWrite() =>
        Assert.True(new UnwrittenLocalReadDetector(new CilSlotLivenessAnalyzer(new SlotAccessReader())).Detects(Body([CliValueKind.I4],
            Local(CilOperation.LoadLocalAddress, 0), Op(CilOperation.Pop), Local(CilOperation.LoadLocal, 0), Op(CilOperation.Pop),
            Op(CilOperation.Return))));

    // A loop's read after the store, reached again by the back edge, still follows the store.
    [Fact]
    public void AReadAfterItsWriteInALoopIsNot() =>
        Assert.False(new UnwrittenLocalReadDetector(new CilSlotLivenessAnalyzer(new SlotAccessReader())).Detects(Body([CliValueKind.I4],
            Int(0), Local(CilOperation.StoreLocal, 0), Local(CilOperation.LoadLocal, 0), Op(CilOperation.Pop),
            Local(CilOperation.LoadArgument, 0), Branch(CilOperation.BranchIfTrue, 2), Op(CilOperation.Return))));

    [Fact]
    public void AMissingBodyFails() => Assert.Throws<ArgumentNullException>(() => new UnwrittenLocalReadDetector(new CilSlotLivenessAnalyzer(new SlotAccessReader())).Detects(null!));

    private static CilMethodBody Cleared(CliTypeIdentity cleared) =>
        Body([CliValueKind.ValueType], Local(CilOperation.LoadLocalAddress, 0),
            new(0, 1, CilOperation.InitializeObject, new CilOperand.TypeIdentity(cleared)), Local(CilOperation.LoadLocal, 0),
            Op(CilOperation.Pop), Op(CilOperation.Return)) with
        { LocalSignatureTypes = [Pair] };

    private static CilMethodBody Body(ImmutableArray<CliValueKind> locals, params CilInstruction[] instructions)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "F", true,
            MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.I4), 0);
        return new(method, 4, locals, [.. instructions.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })]);
    }

    private static CilInstruction Op(CilOperation operation) => new(0, 1, operation, new CilOperand.None());

    private static CilInstruction Local(CilOperation operation, int index) => new(0, 1, operation, new CilOperand.Index(index));

    private static CilInstruction Int(int value) => new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static CilInstruction Branch(CilOperation operation, int target) => new(0, 1, operation, new CilOperand.BranchTarget(target));
}
