// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

// while (more) { try { } handler { if (a) goto Left; } handler { goto Left; } } Left: ;
// one to three times in a row: the protected code and its handlers go on with the loop or leave it, so what follows them
// selects between blocks of the loop and the code after it. The first handler leaves or only goes on, the loop's head throws
// or not, and the loop's own way out has code or not.
public sealed class LoopLeftFromHandlersLayoutTests
{
    public static TheoryData<string, string, bool> Ways()
    {
        var ways = new TheoryData<string, string, bool>();
        foreach (var handlers in new[] { "catch", "filter", "both" })
        {
            foreach (var around in new[] { "nothing", "arm", "arm of two", "finally", "fault", "catch", "loop" })
            {
                ways.Add(handlers, around, false);
                ways.Add(handlers, around, true);
            }
        }
        return ways;
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void TheLoopIsLaidOutInPlace(string handlers, string around, bool labels)
    {
        var refused = new List<string>();
        for (var shape = 0; shape < 24; shape++)
        {
            var il = new Il();
            var regions = new List<CilExceptionRegion>();
            for (var n = 0; n <= shape / 8; n++)
            {
                Statement(il, regions, n, handlers, around, firstLeaves: (shape & 1) == 0, headThrows: (shape & 2) == 0, ownWayOut: (shape & 4) == 0);
            }
            il.Emit(CilOperation.LoadInt32, 0);
            il.Emit(CilOperation.Return);

            var method = new ValidatedStructuredMethodBuilderFactory()
                .Create(dispatcherElimination: labels ? DispatcherEliminationPolicy.Reducible : DispatcherEliminationPolicy.Disabled)
                .Build(Validate(il.Body([.. regions])));
            if (method.RejectedLayout is { } reason) refused.Add($"{shape}: {reason}");
        }

        Assert.True(refused.Count == 0, string.Join(Environment.NewLine, refused));
    }

    private static void Statement(Il il, List<CilExceptionRegion> regions, int n, string handlers, string around, bool firstLeaves, bool headThrows, bool ownWayOut)
    {
        il.Label(L("Start"));
        il.Emit(CilOperation.Nop);
        if (around == "arm of two") Condition(CilOperation.BranchIfFalse, "Last");
        if (around.StartsWith("arm", StringComparison.Ordinal))
        {
            // Both ways out of the loop go straight to where the arms meet.
            Condition(CilOperation.BranchIfFalse, "Other");
            Loop("Closed");
            il.Emit(CilOperation.Branch, L("Closed"));
            il.Label(L("Other"));
            il.Emit(CilOperation.Nop);
            Protected();
            if (around == "arm of two")
            {
                il.Emit(CilOperation.Branch, L("Closed"));
                il.Label(L("Last"));
                il.Emit(CilOperation.Nop);
            }
            il.Label(L("Closed"));
            il.Emit(CilOperation.Nop);
            return;
        }
        Loop("Left");
        il.Label(L("Left"));
        il.Emit(CilOperation.Nop);
        if (around == "loop") Condition(CilOperation.BranchIfTrue, "Start");
        else if (around != "nothing")
        {
            il.Emit(CilOperation.Leave, L("Closed"));
            var handler = il.Count;
            il.Emit(around == "catch" ? CilOperation.Pop : CilOperation.Nop);
            if (around == "catch") il.Emit(CilOperation.Leave, L("Closed"));
            else il.Emit(CilOperation.EndFinally);
            Region(around == "catch" ? CilExceptionRegionKind.Catch : around == "fault" ? CilExceptionRegionKind.Fault : CilExceptionRegionKind.Finally,
                "Start", handler, handler, null);
        }
        il.Label(L("Closed"));
        il.Emit(CilOperation.Nop);

        string L(string name) => name + n;

        void Condition(CilOperation branch, string target)
        {
            il.Emit(CilOperation.LoadLocal, new CilOperand.Index(0));
            il.Emit(branch, L(target));
        }

        void Protected()
        {
            var start = il.Count;
            Throwing();
            il.Emit(CilOperation.Leave, L("Guarded"));
            var handler = il.Count;
            il.Emit(CilOperation.Nop);
            il.Emit(CilOperation.EndFinally);
            regions.Add(new(CilExceptionRegionKind.Fault, start, handler - start, handler, il.Count - handler, null, null));
            il.Label(L("Guarded"));
            il.Emit(CilOperation.Nop);
        }

        // It divides, so it may throw.
        void Throwing()
        {
            il.Emit(CilOperation.LoadInt32, 1);
            il.Emit(CilOperation.LoadLocal, new CilOperand.Index(0));
            il.Emit(CilOperation.Divide);
            il.Emit(CilOperation.Pop);
        }

        void Loop(string left)
        {
            il.Emit(CilOperation.Branch, L("Head"));
            il.Label(L("Body"));
            il.Emit(CilOperation.Nop);
            il.Label(L("Try"));
            Throwing();
            il.Emit(CilOperation.Leave, L("Head"));
            var end = il.Count;
            Handler(end, handlers != "catch", () =>
            {
                if (firstLeaves)
                {
                    Condition(CilOperation.BranchIfTrue, "On");
                    il.Emit(CilOperation.Leave, L("Caught"));
                    il.Label(L("On"));
                }
                il.Emit(CilOperation.Leave, L("Head"));
            });
            Handler(end, handlers == "filter", () => il.Emit(CilOperation.Leave, L("Caught")));
            il.Label(L("Head"));
            if (headThrows)
            {
                Condition(CilOperation.BranchIfTrue, "Test");
                il.Emit(CilOperation.LoadNull);
                il.Emit(CilOperation.Throw);
            }
            il.Label(L("Test"));
            Condition(CilOperation.BranchIfFalse, ownWayOut ? "Over" : left);
            il.Emit(CilOperation.Branch, L("Body"));
            il.Label(L("Over"));
            if (ownWayOut)
            {
                il.Emit(CilOperation.Nop);
                il.Emit(CilOperation.Branch, L(left));
            }
            il.Label(L("Caught"));
            il.Emit(CilOperation.Nop);
        }

        void Handler(int end, bool filtered, Action code)
        {
            var filter = il.Count;
            if (filtered)
            {
                il.Emit(CilOperation.Pop);
                il.Emit(CilOperation.LoadInt32, 1);
                il.Emit(CilOperation.EndFilter);
            }
            var handler = il.Count;
            il.Emit(CilOperation.Pop);
            code();
            Region(filtered ? CilExceptionRegionKind.Filter : CilExceptionRegionKind.Catch, "Try", end, handler, filtered ? filter : null);
        }

        void Region(CilExceptionRegionKind kind, string start, int end, int handler, int? filter) =>
            regions.Add(new(kind, il.Offset(L(start)), end - il.Offset(L(start)), handler, il.Count - handler, kind == CilExceptionRegionKind.Catch ? TypeKey : null, filter));
    }
}
