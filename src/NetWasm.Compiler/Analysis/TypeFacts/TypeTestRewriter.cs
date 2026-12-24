// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeFacts;

// A type test the facts decide. One that passes every object goes, and its value stays, null included, as both isinst and
// castclass leave null alone: a test of the value that follows is then a null test, a constant where the constant flow
// knows the value is not null. An isinst that passes none pops its value and pushes null, whose branch folding takes. A
// castclass that passes none stays, as it throws for every object.
internal sealed class TypeTestRewriter(
    ITypeFactBodyAnalyzer analyzer,
    ITypeTestReader tests,
    IReferenceTypeFactReader facts,
    ITypeTestDecider decider) : IMethodRewriteRule
{
    private readonly ITypeFactBodyAnalyzer _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));
    private readonly ITypeTestReader _tests = tests ?? throw new ArgumentNullException(nameof(tests));
    private readonly IReferenceTypeFactReader _facts = facts ?? throw new ArgumentNullException(nameof(facts));
    private readonly ITypeTestDecider _decider = decider ?? throw new ArgumentNullException(nameof(decider));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        TypeFactBody? analyzed = null;
        List<CilInstruction>[]? replacements = null;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var test = body.Instructions[index];
            if (_tests.Read(test) is not { } target ||
                _facts.Read(analyzed ??= _analyzer.Analyze(body), index) is not { } fact)
            {
                continue;
            }
            CilInstruction[]? replacement = _decider.Decide(fact, target) switch
            {
                TypeTestAnswer.Always => [Bare(test, CilOperation.Nop)],
                TypeTestAnswer.Never when test.Operation == CilOperation.IsInstance =>
                    [Bare(test, CilOperation.Pop), Bare(test, CilOperation.LoadNull)],
                _ => null,
            };
            if (replacement is null)
            {
                continue;
            }
            replacements ??= [.. body.Instructions.Select(static original => new List<CilInstruction> { original })];
            replacements[index] = [.. replacement];
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);
    }

    private static CilInstruction Bare(CilInstruction instruction, CilOperation operation) =>
        instruction with { Operation = operation, Operand = new CilOperand.None() };
}
