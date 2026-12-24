// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Arrays.LoopVersions;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Arrays.LoopVersions.LoopVersionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Arrays.LoopVersions;

// One counted loop reading a span at start + index, with the locals and blocks the planner's actors read.
internal static class LoopVersionFixtures
{
    public const int Counter = 0, Start = 1, At = 2, Length = 3;

    public const int Body = 3, Check = 7, Throw = 8, Increment = 10, Test = 14, Exit = 17;

    // for (i = 0; i < 10; i++) { if ((uint)(start + i) >= (uint)length) return 0; } return 0;
    public static CilMethodBody SpanRead(Action<CilBuilder>? exit = null)
    {
        var code = new CilBuilder()
            .Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, Counter).Branch(CilOperation.Branch, "test")
            .Label("body")
            .Local(CilOperation.LoadLocal, Start).Local(CilOperation.LoadLocal, Counter).Op(CilOperation.Add)
            .Local(CilOperation.LoadLocal, Length).Branch(CilOperation.BranchIfLessThanUnsigned, "ok")
            .Op(CilOperation.LoadInt32, 0).Return()
            .Label("ok")
            .Local(CilOperation.LoadLocal, Counter).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add)
            .Local(CilOperation.StoreLocal, Counter)
            .Label("test")
            .Local(CilOperation.LoadLocal, Counter).Op(CilOperation.LoadInt32, 10)
            .Branch(CilOperation.BranchIfLessThanSigned, "body");
        if (exit is null) code.Op(CilOperation.LoadInt32, 0).Return();
        else exit(code);
        return Method(code);
    }

    public static CilMethodBody Method(CilBuilder code) => LoopFixture.Body(code);

    public static ValidatedControlFlowGraph Flow(CilMethodBody body) => LoopFixture.Validated(LoopFixture.Method(body));

    public static int BlockAt(ValidatedControlFlowGraph flow, int offset) => flow.Graph.GetBlockAtOffset(offset).Index;

    public static ArrayLoopInduction Induction(
        ValidatedControlFlowGraph flow, int guard, int body, int increment, params int[] offsets) =>
        new(Counter, -1, BlockAt(flow, guard), BlockAt(flow, body), increment,
            [.. offsets.Select(offset => BlockAt(flow, offset))]);

    public static ArrayLoopInduction SpanLoop(ValidatedControlFlowGraph flow) =>
        Induction(flow, Test, Body, Increment, Body, Increment, Test);

    // A compare branch at Check in block 1 of a loop over blocks 1 to 3, with the given operands.
    public static LoopCheckCandidate Candidate(
        ValueOrigin index,
        ValueOrigin length,
        CilOperation operation = CilOperation.BranchIfLessThanUnsigned,
        int[]? stored = null,
        CliValueKind first = CliValueKind.I4,
        CliValueKind second = CliValueKind.I4) =>
        new(new CilInstruction(Check, Throw, operation, new CilOperand.BranchTarget(Increment)), 1, [first, second],
            [index, length], new ArrayLoopInduction(Counter, -1, 3, 1, Increment, [1, 2, 3]) { Lookahead = 1, LengthLocal = 9 },
            Changes(stored ?? []));

    // The loop's changes where its blocks store these locals.
    public static LoopChanges Changes(params int[] stored) =>
        new(Counter, stored.Distinct().ToDictionary(local => local, _ => 1), new HashSet<int>());

    public static ValueOrigin Sum(int local, int other, int offset = 0, int? term = null) =>
        new(local, offset, false, false, other, term);

    public static ValueOrigin Read(int local, int offset = 0) => new(local, offset, false);

    public static ValueOrigin Constant(int value) => new(null, value, true);
}
