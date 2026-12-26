// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeNames;

// Type.Name, FullName or ToString() of a type the compiler knows is its text, wherever the Type came from in the method:
// "..." + typeof(T), whose null test stands between the two, and x.GetType().Name where x can be of one type only. The
// Type is dropped rather than not pushed, so GetType() still throws for a null x.
internal sealed class KnownTypeNameCallRewriter(
    ITypeNameCallReader calls,
    IKnownTypeBodyAnalyzer types,
    IClosedTypeNameReader names) : IMethodRewriteRule
{
    private readonly ITypeNameCallReader _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IKnownTypeBodyAnalyzer _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IClosedTypeNameReader _names = names ?? throw new ArgumentNullException(nameof(names));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        // Following values costs an analysis of the method, so only one that both reads a name and names a type pays it.
        if (!instructions.Any(instruction => IsCall(instruction) && _calls.Read(instruction) is not null) ||
            _types.Analyze(body) is not { } known)
        {
            return body;
        }
        List<CilInstruction>[]? replacements = null;
        for (var index = 0; index < instructions.Length; index++)
        {
            var call = instructions[index];
            if (!IsCall(call) || _calls.Read(call) is not { } kind ||
                !known.Validated.InstructionEntryStacks.TryGetValue(call.Offset, out var stack) ||
                known.Origins.Producer(call.Offset, stack.Length - 1) is not { } producer ||
                !known.Types.TryGetValue(producer, out var type) ||
                _names.Read(kind, type) is not { } name)
            {
                continue;
            }
            replacements ??= [.. instructions.Select(static original => new List<CilInstruction> { original })];
            replacements[index] =
            [
                call with { Operation = CilOperation.Pop, Operand = new CilOperand.None() },
                call with { Operation = CilOperation.LoadString, Operand = new CilOperand.UserString(name) },
            ];
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);
    }

    private static bool IsCall(CilInstruction instruction) =>
        instruction.Operation is CilOperation.Call or CilOperation.CallVirtual;
}
