// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

using NetWasm.Compiler.ControlFlow.Blocks;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow;

public sealed class ControlFlowGraphBuilderFactory : IControlFlowGraphBuilderFactory
{
    private readonly ICilExceptionRegionValidator _exceptionRegions;

    public ControlFlowGraphBuilderFactory()
        : this(CilExceptionRegionValidatorFactory.Create())
    {
    }

    public ControlFlowGraphBuilderFactory(ICilExceptionRegionValidator exceptionRegions)
    {
        _exceptionRegions = exceptionRegions ??
            throw new ArgumentNullException(nameof(exceptionRegions));
    }

    public IControlFlowGraphBuilder Create() =>
        new CilControlFlowGraphBuilder(_exceptionRegions, new BlockLeaderFinder(), new BasicBlockCutter(),
            new BlockSuccessorFinder(), new ExceptionalSuccessorFinder(new ExceptionalTransferClassifier()), new ReachableBlockFinder());
}
