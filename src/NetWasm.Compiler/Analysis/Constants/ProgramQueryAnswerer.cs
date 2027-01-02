// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal sealed class ProgramQueryAnswerer(IProgramQueryCallClassifier calls, IMethodSpecializer rewrites) : IProgramQueryAnswerer
{
    private readonly IProgramQueryCallClassifier _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IMethodSpecializer _rewrites = rewrites ?? throw new ArgumentNullException(nameof(rewrites));

    public ImmutableDictionary<string, CilMethodBody> Answer(IEnumerable<ManagedMethodBody> callers, bool answer)
    {
        ArgumentNullException.ThrowIfNull(callers);
        return callers.ToImmutableDictionary(body => body.Method.CanonicalName, body => Answered(body.Body, answer), StringComparer.Ordinal);
    }

    private CilMethodBody Answered(CilMethodBody body, bool answer)
    {
        var replacements = body.Instructions
            .Select(instruction => _calls.Calls(instruction) ? Loaded(instruction, answer) : [instruction]).ToArray();
        return _rewrites.Rewrite(RenumberedInstructions.Splice(body, replacements));
    }

    // The arguments are dropped, and the answer takes the call's place.
    private static List<CilInstruction> Loaded(CilInstruction call, bool answer) =>
    [
        .. ((CilOperand.MethodInstance)call.Operand).Value.Signature.ParameterSignatureTypes
            .Select(_ => call with { Operation = CilOperation.Pop, Operand = new CilOperand.None() }),
        call with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(answer ? 1 : 0) },
    ];
}
