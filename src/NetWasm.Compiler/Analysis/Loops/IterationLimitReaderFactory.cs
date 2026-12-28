// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal sealed class IterationLimitReaderFactory(IControlFlowGraphBuilder graphs, ITypedStackValidator stacks, IComparedValueRangesFactory ranges) :
    IIterationLimitReaderFactory
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IComparedValueRangesFactory _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));

    public IIterationLimitReader Create(CilMethodBody body) => new IterationLimitReader(body, _graphs, _stacks, _ranges);
}
