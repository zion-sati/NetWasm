// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

// if (a)
// {
//     while (b) { try { } catch when (true) { goto Met; } catch { } if (c) goto Second; }
//     Second: try { } catch { }
//     Met: ;
// }
// else { try { } finally { } }
// several times in a row, with either arm first, the loop's second way out or its next step first, its test at either end,
// the loop's end going on at Second, Met, after the arms or not at all, and the handler at Met, after the arms or after
// all of them. The protected block's ways out are the loop's next step, which the dispatcher around it has, and the place
// where the code around it stops: it needs no dispatcher of its own, which would not have the loop's start.
public sealed class LoopInAnArmLayoutTests
{
    public static TheoryData<string, string, string> Ways()
    {
        var ways = new TheoryData<string, string, string>();
        foreach (var clauses in new[] { "filter", "catch", "both" })
        {
            foreach (var left in new[] { "Second", "Met", "End", "Return" })
            {
                foreach (var caught in new[] { "Met", "End", "Last" }) ways.Add(clauses, left, caught);
            }
        }
        return ways;
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void TheLoopIsLaidOutInPlace(string clauses, string left, string caught)
    {
        var refused = new List<string>();
        for (var shape = 0; shape < 24; shape++)
        {
            var il = new Il();
            var regions = new List<CilExceptionRegion>();
            for (var n = 0; n <= shape / 8; n++)
            {
                Statement(il, regions, n, loopArmFalls: (shape & 1) != 0, goesOnByBranch: (shape & 2) != 0, testedFirst: (shape & 4) != 0, clauses, left, caught);
            }
            il.Label("Last");
            il.Emit(CilOperation.LoadInt32, 0);
            il.Emit(CilOperation.Return);

            var body = il.Body([.. regions]);
            foreach (var labels in new[] { DispatcherEliminationPolicy.Disabled, DispatcherEliminationPolicy.Reducible })
            {
                var method = new ValidatedStructuredMethodBuilderFactory().Create(dispatcherElimination: labels).Build(Validate(body));
                if (method.RejectedLayout is { } reason) refused.Add($"{shape}, {labels}: {reason}");
            }
        }

        Assert.Equal([], refused);
    }

    private static void Statement(Il il, List<CilExceptionRegion> regions, int n, bool loopArmFalls, bool goesOnByBranch, bool testedFirst, string clauses, string left, string caught)
    {
        Condition(loopArmFalls ? CilOperation.BranchIfTrue : CilOperation.BranchIfFalse, loopArmFalls ? "Other" : "Loop");
        if (!loopArmFalls)
        {
            Other();
            il.Emit(CilOperation.Branch, L("End"));
            Loop();
        }
        else
        {
            Loop();
            il.Emit(CilOperation.Branch, L("End"));
            Other();
        }
        il.Label(L("End"));
        il.Emit(CilOperation.Nop);

        string L(string name) => name == "Last" ? name : name + n;

        void Condition(CilOperation branch, string target)
        {
            il.Emit(CilOperation.LoadLocal, new CilOperand.Index(0));
            il.Emit(branch, L(target));
        }

        void Loop()
        {
            il.Label(L("Loop"));
            il.Emit(CilOperation.Nop);
            if (testedFirst) { il.Label(L("Test")); Condition(CilOperation.BranchIfFalse, "Left"); }
            else il.Emit(CilOperation.Branch, L("Test"));
            il.Label(L("Body"));
            il.Emit(CilOperation.Nop);
            Protected("First", clauses, caught, "After");
            il.Label(L("After"));
            if (goesOnByBranch) { Condition(CilOperation.BranchIfFalse, "Step"); il.Emit(CilOperation.Branch, L("Second")); }
            else Condition(CilOperation.BranchIfTrue, "Second");
            il.Label(L("Step"));
            il.Emit(CilOperation.Nop);
            if (testedFirst) il.Emit(CilOperation.Branch, L("Test"));
            else { il.Label(L("Test")); Condition(CilOperation.BranchIfTrue, "Body"); }
            il.Label(L("Left"));
            il.Emit(CilOperation.Nop);
            if (left == "Return") { il.Emit(CilOperation.LoadInt32, 0); il.Emit(CilOperation.Return); }
            else if (left != "Second") il.Emit(CilOperation.Branch, L(left));
            il.Label(L("Second"));
            il.Emit(CilOperation.Nop);
            Protected("Later", "catch", "Met", "Met");
            il.Label(L("Met"));
            il.Emit(CilOperation.Nop);
        }

        void Protected(string name, string clauses, string first, string last)
        {
            il.Label(L(name));
            il.Emit(CilOperation.Nop);
            il.Emit(CilOperation.LoadInt32, 1);
            il.Emit(CilOperation.Pop);
            Throwing();
            il.Emit(CilOperation.Leave, L(last));
            var end = il.Count;
            if (clauses != "catch")
            {
                il.Emit(CilOperation.Pop);
                il.Emit(CilOperation.LoadInt32, 1);
                il.Emit(CilOperation.EndFilter);
                var handler = il.Count;
                il.Emit(CilOperation.Pop);
                il.Emit(CilOperation.Leave, L(first));
                regions.Add(new(CilExceptionRegionKind.Filter, il.Offset(L(name)), end - il.Offset(L(name)), handler, il.Count - handler, null, end));
            }
            if (clauses != "filter")
            {
                var handler = il.Count;
                il.Emit(CilOperation.Pop);
                il.Emit(CilOperation.Leave, L(clauses == "catch" ? first : last));
                regions.Add(new(CilExceptionRegionKind.Catch, il.Offset(L(name)), end - il.Offset(L(name)), handler, il.Count - handler, TypeKey, null));
            }
        }

        void Other()
        {
            il.Label(L("Other"));
            il.Emit(CilOperation.Nop);
            var start = il.Count;
            Throwing();
            il.Emit(CilOperation.Leave, L("Closed"));
            var handler = il.Count;
            il.Emit(CilOperation.Nop);
            il.Emit(CilOperation.EndFinally);
            regions.Add(new(CilExceptionRegionKind.Fault, start, handler - start, handler, il.Count - handler, null, null));
            il.Label(L("Closed"));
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
    }
}
