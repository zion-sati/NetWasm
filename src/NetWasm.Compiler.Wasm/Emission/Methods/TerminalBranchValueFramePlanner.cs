// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// Plans storage placement only. Root publication and exception ownership remain
// separate emission contracts; a plan does not authorize changing either one.
//
// A method whose body is an if, after regions that need no frame, and whose frames only one side of
// it needs, enters them on that side. Either one arm always returns or throws, so what follows the if belongs to the
// other arm alone; or both arms flow into a straight-line tail that ends the method, which each
// arm then carries where tails may be copied; or, when the method needs only a root frame and no
// safepoint after the if holds a root, the framed arm leaves the frame where it ends and the code
// after the if runs without one, which copies nothing (`if (full) Grow(); buffer[n++] = b;`). The
// root frame moves with the value frame when no safepoint outside the framed side holds a root. An
// argument the frame holds is copied in where the framed side begins, so only that side may take
// its address; the other side reads the parameter.
internal sealed class TerminalBranchValueFramePlanner(IFrameMoveEligibilityDecider eligibility,
    IStructuredRegionBlockCollector collector, IFrameUseFinder uses, IRootedSafepointFinder safepoints,
    ITerminalBranchPlacer placer) : ITerminalBranchValueFramePlanner
{
    private readonly IFrameMoveEligibilityDecider _eligibility = eligibility ?? throw new ArgumentNullException(nameof(eligibility));
    private readonly IStructuredRegionBlockCollector _collector = collector ?? throw new ArgumentNullException(nameof(collector));
    private readonly IFrameUseFinder _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IRootedSafepointFinder _safepoints = safepoints ?? throw new ArgumentNullException(nameof(safepoints));
    private readonly ITerminalBranchPlacer _placer = placer ?? throw new ArgumentNullException(nameof(placer));

    public TerminalBranchValueFramePlan? Plan(StructuredMethod method, ValueFrameLayout layout, MethodRootMap roots,
        bool copyTails)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(roots);
        if (!_eligibility.Decide(method, layout, roots, copyTails))
        {
            return null;
        }

        var regions = method.Body.Regions;
        var regionBlocks = new IReadOnlySet<StructuredBlockId>[regions.Length];
        for (var index = 0; index < regions.Length; index++)
        {
            var blocks = new HashSet<StructuredBlockId>();
            if (!_collector.Collect(regions[index], blocks))
            {
                return null;
            }
            regionBlocks[index] = blocks;
        }
        var all = regionBlocks.SelectMany(blocks => blocks).ToHashSet();
        if (_uses.Find(method, layout, all) is not { } required || _safepoints.Find(method, roots, all) is not { } rooted)
        {
            return null;
        }
        var facts = new TerminalFrameFacts(method, layout, roots, [.. regionBlocks], required, rooted, copyTails);

        // The if goes as deep into the body as it can: the regions before the first that needs a frame run
        // without one (the checks a method makes of its arguments before it does anything, as
        // `if (buffer == null) throw ...; if (n <= 0) return 0;` before `if (n <= 8) copy bytes; else
        // Buffer.BlockCopy(...)`), and that region, an if, places the frames in its arms. Failing that, the
        // body's leading if does.
        var first = Array.FindIndex(regionBlocks, blocks => blocks.Overlaps(required) || blocks.Overlaps(rooted.Blocks));
        return first > 0 && first < regions.Length - 1 ? _placer.Place(facts, first) ?? _placer.Place(facts, 0) : _placer.Place(facts, 0);
    }
}
