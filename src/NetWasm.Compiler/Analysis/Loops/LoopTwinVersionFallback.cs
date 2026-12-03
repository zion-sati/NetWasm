// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// A failed test returns what the method's loop twin returns for the method's arguments (LoopVersionPlacementPolicy.
// MethodTwin), where every way to the tests does nothing but read and compute (IEffectFreeEntryPaths): the twin, the
// method's body without the copies, then does all the method would have done from its entry, and the method's function
// keeps only the copy. Elsewhere the original loop stays beside the copy. The twin records its stack trace locations in
// the method's frame, so a trace shows the method once, at the line that threw.
internal sealed class LoopTwinVersionFallback(IEffectFreeEntryPaths paths) : ILoopVersionFallback
{
    private readonly IEffectFreeEntryPaths _paths = paths ?? throw new ArgumentNullException(nameof(paths));

    public ImmutableArray<CilInstruction> Fallback(CilMethodBody body, int jump, IReadOnlyList<int> entries)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(entries);
        if (body.MethodInstance is not { } method || !LoopTwins.Twins(method.Definition) ||
            !_paths.Reach(body, [jump, .. entries]))
        {
            return [];
        }
        var line = body.Instructions[jump].LineOffset;
        CilInstruction Instruction(CilOperation operation, CilOperand operand) =>
            new(0, 1, operation, operand) { SequencePointOffset = line };
        var arguments = method.Signature.ParameterTypes.Length + (method.Definition.IsStatic ? 0 : 1);
        return
        [
            .. Enumerable.Range(0, arguments).Select(index => Instruction(CilOperation.LoadArgument, new CilOperand.Index(index))),
            Instruction(CilOperation.Call, new CilOperand.MethodInstance(LoopTwins.Of(method))),
            Instruction(CilOperation.Return, new CilOperand.None()),
        ];
    }
}
