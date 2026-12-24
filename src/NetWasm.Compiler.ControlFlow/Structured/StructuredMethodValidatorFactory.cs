// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structured;

public sealed class StructuredMethodValidatorFactory : IStructuredMethodValidatorFactory
{
    public IStructuredMethodValidator Create()
    {
        var finder = new StructuredSourceInstructionFinder();
        var instructions = new StructuredSourceInstructionMatcher(finder);
        return new StructuredMethodValidator(
            new StructuredInstructionContractValidator(
                new StructuredSourceIndexer(),
                instructions,
                new StructuredExitMatcher(finder, instructions, new StructuredBranchTargetMatcher()),
                new StructuredBlockRangeMatcher()),
            new StructuredBlockOwnershipValidator(),
            StructuredTargetValidatorFactory.Create(),
            new StructuredExceptionValidatorFactory().Create(),
            new StructuredStackContractValidator(),
            new StructuredEdgeValidator());
    }
}
