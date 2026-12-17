// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

// How far inlining may grow one method, across all its rounds: .NET's JIT's inline budget (InlineStrategy and
// DefaultPolicy::BudgetCheck, src/coreclr/jit/inline.cpp and inlinepolicy.cpp), between a floor and a ceiling.
//
// The JIT estimates the time it takes to compile the method, 60 plus 3 for each byte of its IL, and lets inlining raise
// that estimate to 22 times as much (DEFAULT_INLINE_BUDGET). An inline adds -14 plus 2 for each byte of the callee's IL,
// counted once specialization has folded its branches away, as the JIT discounts the branches it folds
// (EstimatedTotalILSize). Over the budget the JIT still takes a callee of at most 12 bytes of IL, about the size of its
// call, and a callee that asks to be inlined where the method itself calls it (DEFAULT_MAX_FORCE_INLINE_DEPTH).
//
// A callee the JIT never inlines, past the 128 bytes of IL it weighs a callee by (JitExtDefaultPolicyMaxIL) and not
// asking to be inlined, is one it compiles as a method of its own, with a budget of its own. The policies here inline
// some, as the speed policy does a by-reference callee of any size: it brings its budget along, as if it were the
// method's own IL, so the calls it makes are not starved by the method it joins.
//
// Whatever the budget, a method is inlined into while it holds at most MinimumInstructions instructions, and never past
// MaximumInstructions, which keeps its function far below the size past which an engine stops optimizing it. Nops do not
// count there, as they are what specialization left of the code it folded away; MaximumLength bounds every instruction,
// nops too, which keeps compilation time proportional to the input.
internal sealed class ManagedInliningBudget
{
    // DEFAULT_INLINE_BUDGET: how many times the method's estimated compile time inlining may raise it to.
    internal const int TimeBudget = 22;

    // JitExtDefaultPolicyMaxIL: the most IL the JIT weighs a callee that does not ask to be inlined by.
    internal const int MaximumInlineILBytes = 128;

    // The most IL of a callee the JIT takes over the budget (skipBudgetChecksSize in DefaultPolicy::BudgetCheck).
    internal const int OverBudgetILBytes = 12;

    // A method is inlined into while it holds this many instructions that are not nops, whatever the budget.
    internal const int MinimumInstructions = 4096;

    // The most instructions that are not nops inlining may grow a method to. JavaScriptCore never compiles a function of
    // more than 100,000 bytes with its optimizing tier (maximumOMGCandidateCost); a method compiles to 9 to 16 bytes an
    // instruction.
    internal const int MaximumInstructions = 6144;

    // The most instructions, nops included, inlining may grow a method to.
    internal const int MaximumLength = 16384;

    private long _time;
    private long _budget;

    private ManagedInliningBudget(InliningCost cost)
    {
        _time = cost.Time;
        _budget = cost.Budget;
    }

    private enum Decision
    {
        Floor,
        BringsItsBudget,
        WithinBudget,
        OverBudgetSize,
        RequestedByTheMethod,
        Ceiling,
        Length,
        Budget,
    }

    // What inlining has spent so far, and the budget.
    internal InliningCost Cost => new(_time, _budget);

    // The budget of a method, going on from what earlier inlining into its body spent. A body nothing was inlined into is
    // the method's own IL, which runs to one past its furthest source offset; inlined code keeps the source offset of
    // the call it replaced.
    internal static ManagedInliningBudget Of(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.Inlining is { } cost)
        {
            return new(cost);
        }
        var furthest = -1;
        foreach (var instruction in body.Instructions)
        {
            furthest = Math.Max(furthest, instruction.SourceOffset);
        }
        var time = RootTime(furthest + 1);
        return new(new(time, TimeBudget * time));
    }

    // Whether a call may be inlined, leaving the method with the given instructions that are not nops and the given
    // instructions in all.
    internal bool Admits(long callSite, ManagedInliningPlan plan, int instructions, int length) =>
        Decide(callSite, plan, instructions, length) < Decision.Ceiling;

    private Decision Decide(long callSite, ManagedInliningPlan plan, int instructions, int length)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return instructions > MaximumInstructions ? Decision.Ceiling
            : length > MaximumLength ? Decision.Length
            : instructions <= MinimumInstructions ? Decision.Floor
            : BringsItsBudget(plan) ? Decision.BringsItsBudget
            : _time + InlineTime(plan.ILBytes) <= _budget ? Decision.WithinBudget
            : plan.ILBytes <= OverBudgetILBytes ? Decision.OverBudgetSize
            // A call the method makes itself has a positive call site; an inlined body's calls have the top bit set.
            : plan.Method.Definition.IsAggressiveInlining && callSite > 0 ? Decision.RequestedByTheMethod
            : Decision.Budget;
    }

    // Records an inline.
    internal void Charge(ManagedInliningPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (BringsItsBudget(plan))
        {
            var time = RootTime(plan.ILBytes);
            _time += time;
            _budget += TimeBudget * time;
            return;
        }
        _time += InlineTime(plan.ILBytes);
    }

    private static long RootTime(int ilBytes) => 60 + 3L * ilBytes;

    private static long InlineTime(int ilBytes) => -14 + 2L * ilBytes;

    private static bool BringsItsBudget(ManagedInliningPlan plan) =>
        plan.ILBytes > MaximumInlineILBytes && !plan.Method.Definition.IsAggressiveInlining;
}
