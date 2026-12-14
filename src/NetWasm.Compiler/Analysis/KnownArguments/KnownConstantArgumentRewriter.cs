// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// A known-argument copy's constants applied: each load of an argument the copy fixes to a constant, where the
// definitions it reads all give one constant (KnownArgumentValueReader), becomes an ldc.i4 of it, and constant folding
// does the rest (compares, branches and lowered switches). A stored constant counts only where the parameter's type
// admits it (IKnownConstantDomain): starg truncates to the parameter's type, so 300 stored to a byte enum loads as 44,
// and a value outside the type's domain is left to load as it is. The copy's own value was checked when the copy was
// made. Like KnownArgumentBodyRewriter, the chain runs it before folding and again after, for loads after a store a fold
// has settled.
internal sealed class KnownConstantArgumentRewriter(
    IKnownValueBodyAnalyzer analyzer,
    IKnownArgumentValueReader values,
    IKnownConstantDomain constants) : IMethodRewriteRule
{
    private readonly IKnownValueBodyAnalyzer _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));
    private readonly IKnownArgumentValueReader _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly IKnownConstantDomain _constants = constants ?? throw new ArgumentNullException(nameof(constants));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.MethodInstance is not { KnownArguments: { } known } method ||
            known.Arguments.Where(static argument => argument.Value is KnownInt32).Select(static argument => argument.Index)
                .ToArray() is not { Length: > 0 } fixedArguments)
        {
            return body;
        }

        var analyzed = _analyzer.Analyze(body, fixedArguments);
        CilInstruction[]? rewritten = null;
        for (var load = 0; load < body.Instructions.Length; load++)
        {
            // A load of an argument not fixed reads no definitions (the analysis follows only the fixed ones), so no value.
            if (body.Instructions[load] is not { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } instruction ||
                _values.Read(analyzed, load) is not KnownInt32 constant ||
                KnownArgumentParameters.TypeOf(method, argument) is not { } type ||
                !_constants.Admits(type, constant.Value))
            {
                continue;
            }
            rewritten ??= [.. body.Instructions];
            rewritten[load] = instruction with
            {
                Operation = CilOperation.LoadInt32,
                Operand = new CilOperand.ConstantI4(constant.Value),
            };
        }
        return rewritten is null ? body : body with { Instructions = [.. rewritten] };
    }
}
