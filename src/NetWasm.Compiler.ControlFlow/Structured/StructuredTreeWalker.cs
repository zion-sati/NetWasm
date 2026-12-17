// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structured;

// Template method: walks a sequence of structured code and every sequence nested in it, in reading order, without
// recursion. Structured code nests as deep as its labeled blocks, conditionals and dispatchers (a switch through a table
// nests a labeled block per target, an else-if chain a conditional per arm), and the browser compiler runs on the
// engine's stack, so the nesting lives in a heap stack here. Each region in a sequence is a leaf (VisitLeaf) or, when
// it descends, Enter, then each of its bodies in reading order, each after EnterBody gives the context it runs under,
// then Leave. A hook can schedule more sequences or work, which run as soon as the hook returns,
// before the walk goes on; that is how a walk reaches code held outside the tree, such as an exception group's.
public abstract class StructuredTreeWalker<TRegion, TSequence, TContext>
    where TRegion : class
    where TSequence : class
{
    private readonly Stack<Step> _steps = new();
    private readonly List<Step> _scheduled = [];

    // Whether a hook stopped the walk: every walk under way returns without visiting more.
    protected bool Stopped { get; private set; }

    // Walks the sequence and the work it schedules, and returns once all of it is walked. A hook may call it for a
    // sequence of its own; that walk is done when the call returns.
    public void Walk(TSequence sequence, TContext context)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        Drive(Step.Of(sequence, context));
    }

    // Runs the work and what it schedules, and returns once all of it is walked.
    protected void Run(Action work)
    {
        ArgumentNullException.ThrowIfNull(work);
        Drive(Step.Of(work));
    }

    // Walks the sequence as soon as the running hook returns, before the walk goes on. What one hook schedules runs
    // in the order it is scheduled.
    protected void Schedule(TSequence sequence, TContext context)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        _scheduled.Add(Step.Of(sequence, context));
    }

    // Runs the work as soon as the running hook returns, in order with the sequences it schedules.
    protected void Schedule(Action work)
    {
        ArgumentNullException.ThrowIfNull(work);
        _scheduled.Add(Step.Of(work));
    }

    protected void Stop() => Stopped = true;

    protected abstract ImmutableArray<TRegion> RegionsOf(TSequence sequence);

    // The number of sequences the region holds; a region with none is a leaf.
    protected abstract int BodyCountOf(TRegion region);

    protected abstract TSequence BodyOf(TRegion region, int index);

    // Whether the walk visits the region's bodies; otherwise the region is a leaf.
    protected abstract bool Descends(TRegion region);

    protected abstract void VisitLeaf(TRegion region, TContext context);

    protected virtual void Enter(TRegion region, TContext context)
    {
    }

    // Runs before the region's body at index and gives the context the body runs under.
    protected virtual TContext EnterBody(TRegion region, int index, TContext context) => context;

    protected virtual void Leave(TRegion region, TContext context)
    {
    }

    private void Drive(Step first)
    {
        var floor = _steps.Count;
        _steps.Push(first);
        while (_steps.Count > floor && !Stopped)
        {
            var step = _steps.Pop();
            switch (step.Kind)
            {
                case StepKind.Sequence:
                    ContinueSequence(step);
                    break;
                case StepKind.Region:
                    ContinueRegion(step);
                    break;
                default:
                    step.Action!();
                    PushScheduled();
                    break;
            }
        }

        while (_steps.Count > floor)
        {
            _steps.Pop();
        }
    }

    private void ContinueSequence(Step step)
    {
        var regions = RegionsOf(step.Sequence!);
        if (step.Next == regions.Length)
        {
            return;
        }

        _steps.Push(step with { Next = step.Next + 1 });
        var region = regions[step.Next];
        if (!Descends(region))
        {
            VisitLeaf(region, step.Context);
            PushScheduled();
            return;
        }

        Enter(region, step.Context);
        _steps.Push(new Step(StepKind.Region, region, null, step.Context, 0, null));
        PushScheduled();
    }

    private void ContinueRegion(Step step)
    {
        var region = step.Region!;
        if (step.Next == BodyCountOf(region))
        {
            Leave(region, step.Context);
            PushScheduled();
            return;
        }

        _steps.Push(step with { Next = step.Next + 1 });
        _steps.Push(Step.Of(BodyOf(region, step.Next), EnterBody(region, step.Next, step.Context)));
        PushScheduled();
    }

    // The scheduled work goes above the step that resumes the walk, the first scheduled on top.
    private void PushScheduled()
    {
        for (var index = _scheduled.Count - 1; index >= 0; index--)
        {
            _steps.Push(_scheduled[index]);
        }

        _scheduled.Clear();
    }

    private enum StepKind
    {
        Sequence,
        Region,
        Work,
    }

    // A sequence and the index of its next region, a region and the index of its next body, or scheduled work.
    private readonly record struct Step(
        StepKind Kind,
        TRegion? Region,
        TSequence? Sequence,
        TContext Context,
        int Next,
        Action? Action)
    {
        public static Step Of(TSequence sequence, TContext context) =>
            new(StepKind.Sequence, null, sequence, context, 0, null);

        public static Step Of(Action work) => new(StepKind.Work, null, null, default!, 0, work);
    }
}
