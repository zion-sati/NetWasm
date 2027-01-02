// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;

// The dispatcher's blocks are laid out as a range that its exits end (StructuringRange.Exits). Each exit's code then
// takes its place there and leaves the labeled block around it all, as it left the dispatcher.
internal sealed class LabeledDispatcherBuilder(
    IDispatcherRangeFinder ranges,
    IReducibleControlFlowStructurer layouts,
    IDispatcherExitPlacer places,
    IFreeLabelFinder labels) : ILabeledDispatcherBuilder
{
    private readonly IDispatcherRangeFinder _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));
    private readonly IReducibleControlFlowStructurer _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IDispatcherExitPlacer _places = places ?? throw new ArgumentNullException(nameof(places));
    private readonly IFreeLabelFinder _labels = labels ?? throw new ArgumentNullException(nameof(labels));

    public StructuredLabeledBlockDraft? Build(ValidatedControlFlowGraph validated, StructuredDispatcherDraft dispatcher)
    {
        ArgumentNullException.ThrowIfNull(validated);
        ArgumentNullException.ThrowIfNull(dispatcher);
        if (_ranges.Find(validated.Graph, dispatcher) is not { } range ||
            _layouts.Structure(validated, range) is not { } layout)
        {
            return null;
        }
        var end = _labels.Find(validated.Graph, layout);
        return new(end, _places.Place(layout, [.. dispatcher.Exits.Where(exit => range.Exits.Contains(exit.TargetBlock))], end))
        {
            OriginBlock = range.Entry,
        };
    }
}
