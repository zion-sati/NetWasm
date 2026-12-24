// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncBodyRewriter : IRuntimeAsyncBodyRewriter
{
    private readonly IRuntimeAsyncMarkRewriter _marks;
    private readonly IRuntimeAsyncInstructionRewriter _instructions;

    public RuntimeAsyncBodyRewriter(IRuntimeAsyncMarkRewriter marks, IRuntimeAsyncInstructionRewriter instructions)
    {
        _marks = marks ?? throw new ArgumentNullException(nameof(marks));
        _instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));
    }

    public ImmutableArray<CilBodyElement> Rewrite(RuntimeAsyncRewriteRequest request)
    {
        var labelOffsets = new Dictionary<CilBodyLabel, int>(ReferenceEqualityComparer.Instance);
        foreach (var (labelOffset, label) in request.Reading.Labels) labelOffsets.Add(label, labelOffset);
        var elements = ImmutableArray.CreateBuilder<CilBodyElement>();
        var offset = -1;
        foreach (var element in request.Reading.Draft.Elements)
        {
            if (element is CilBodyElement.Mark mark)
            {
                offset = labelOffsets[mark.Label];
                elements.AddRange(_marks.Rewrite(request, mark, offset));
                continue;
            }
            elements.AddRange(_instructions.Rewrite(request, element, offset));
        }
        return elements.ToImmutable();
    }
}
