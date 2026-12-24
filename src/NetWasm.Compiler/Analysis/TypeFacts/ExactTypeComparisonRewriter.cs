// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeFacts;

// x.GetType() of an object of one class names the class, and its comparison with typeof(U) right after it is the constant
// its answer is (ITypeComparisonFolder), where x is a copy of an object the body creates or of a class with no
// subclasses. ExactObjectTypeRewriter names the class where the object is right before the call. The null check stays.
internal sealed class ExactTypeComparisonRewriter(
    ITypeFactBodyAnalyzer analyzer,
    IReferenceTypeFactReader facts,
    ITypeComparisonFolder comparisons,
    IBranchTargetFinder branchTargets) : IMethodRewriteRule
{
    private readonly ITypeFactBodyAnalyzer _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));
    private readonly IReferenceTypeFactReader _facts = facts ?? throw new ArgumentNullException(nameof(facts));
    private readonly ITypeComparisonFolder _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));
    private readonly IBranchTargetFinder _branchTargets = branchTargets ?? throw new ArgumentNullException(nameof(branchTargets));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        TypeFactBody? analyzed = null;
        IReadOnlySet<int>? targets = null;
        ImmutableArray<CilInstruction>.Builder? rewritten = null;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var call = body.Instructions[index];
            var exact = call switch
            {
                { Operation: CilOperation.GetObjectType, Operand: CilOperand.ExactType { Value: var named } } => named,
                { Operation: CilOperation.GetObjectType, Operand: CilOperand.None } =>
                    _facts.Read(analyzed ??= _analyzer.Analyze(body), index) is { IsExact: true, Type: { IsValueType: false } type }
                        ? type
                        : null,
                _ => null,
            };
            if (exact is null)
            {
                continue;
            }
            rewritten ??= body.Instructions.ToBuilder();
            rewritten[index] = call with { Operand = new CilOperand.ExactType(exact) };
            _comparisons.Fold(body.Instructions, rewritten, index, exact, targets ??= _branchTargets.Find(body.Instructions));
        }
        return rewritten is null ? body : body with { Instructions = rewritten.ToImmutable() };
    }
}
