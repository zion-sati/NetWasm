// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// The ranges run over the whole method, so they are found when the first loop asks for its own.
internal sealed class IterationLimitReaderFactory(
    IControlFlowGraphBuilder graphs, ITypedStackValidator stacks, IComparedValueRangesFactory ranges,
    INonFallthroughEntryFinder entries, IAddressTakenVariableFinder addresses) : IIterationLimitReaderFactory
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IComparedValueRangesFactory _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IAddressTakenVariableFinder _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));

    public IIterationLimitReader Create(CilMethodBody body)
    {
        var compared = new Lazy<IComparedValueRanges>(() => _ranges.Create(body, _stacks.Validate(_graphs.Build(body))));
        return new SmallestIterationLimitReader(
            [new IterationLimitReader(body, compared), new RemainderLimitReader(body, compared, _entries, _addresses)]);
    }
}
