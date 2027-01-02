// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

internal sealed class InlinedBodyBuilder(
    IBranchTargetRemapper branches,
    IExceptionRegionRemapper regions) : IInlinedBodyBuilder
{
    private readonly IBranchTargetRemapper _branches = branches ?? throw new ArgumentNullException(nameof(branches));
    private readonly IExceptionRegionRemapper _regions = regions ?? throw new ArgumentNullException(nameof(regions));

    public CilMethodBody Build(CilMethodBody body, InliningOutput output)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(output);
        var written = output.Instructions;
        output.Offsets.Add(body.Instructions[^1].NextOffset, written.Count);
        var instructions = ImmutableArray.CreateBuilder<CilInstruction>(written.Count);
        for (var index = 0; index < written.Count; index++)
        {
            var pending = written[index];
            instructions.Add(pending.Instruction with
            {
                Offset = index,
                NextOffset = index + 1,
                OriginalOffset = pending.Instruction.SourceOffset,
                Operand = pending.RemapCallerBranch
                    ? _branches.Remap(pending.Instruction.Operand, output.Offsets)
                    : pending.Instruction.Operand,
            });
        }
        return body with
        {
            Locals = output.Locals.ToImmutable(),
            LocalSignatureTypes = output.LocalTypes.ToImmutable(),
            PinnedLocals = output.Pinned.ToImmutable(),
            Instructions = instructions.MoveToImmutable(),
            // An inner region comes before the ones around it (ECMA-335 II.19), and a callee's lie inside the caller's.
            ExceptionRegions = [.. output.Regions, .. body.ExceptionRegions.Select(region => _regions.Remap(region, output.Offsets))],
        };
    }
}
