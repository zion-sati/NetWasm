// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal sealed class StructuredInstructionContractValidator(
    IStructuredSourceIndexer indexer,
    IStructuredSourceInstructionMatcher instructions,
    IStructuredExitMatcher exits,
    IStructuredBlockRangeMatcher ranges) : IStructuredInstructionContractValidator
{
    private readonly IStructuredSourceIndexer _indexer = indexer ?? throw new ArgumentNullException(nameof(indexer));
    private readonly IStructuredSourceInstructionMatcher _instructions =
        instructions ?? throw new ArgumentNullException(nameof(instructions));
    private readonly IStructuredExitMatcher _exits = exits ?? throw new ArgumentNullException(nameof(exits));
    private readonly IStructuredBlockRangeMatcher _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));

    public void Validate(StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var index = _indexer.Index(method.Header.Instructions);
        foreach (var block in method.Blocks.Values)
        {
            foreach (var instruction in block.Instructions)
            {
                _instructions.Match(instruction, index);
            }
            var exitInstruction = _exits.Match(block.Exit, method, index);
            _ranges.Match(block, exitInstruction, index);
        }
    }
}
