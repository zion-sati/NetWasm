// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// X.GetType() where the program allocates one type only that x's static type admits names that type, as
// ExactObjectTypeRewriter names a sealed one: the receiver keeps its null check, and the Type object is the static one,
// with no lookup and no safepoint. StreamReader's `GetType() != typeof(StreamReader)` guard, in a program that derives
// nothing from StreamReader, then compares two constants. The receiver is `this`, an argument or a local, just before.
internal sealed class SoleAllocatedTypeProgramReducer(
    IGetTypeSiteFinder sites,
    ISoleAllocatedTypeResolver sole,
    ITypeComparisonFolder comparisons,
    IMethodSpecializer rewrites) : IReachableProgramReducer
{
    private readonly IGetTypeSiteFinder _sites = sites ?? throw new ArgumentNullException(nameof(sites));
    private readonly ISoleAllocatedTypeResolver _sole = sole ?? throw new ArgumentNullException(nameof(sole));
    private readonly ITypeComparisonFolder _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));
    private readonly IMethodSpecializer _rewrites = rewrites ?? throw new ArgumentNullException(nameof(rewrites));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        var found = _sites.Find(program);
        var sole = _sole.Resolve(program, found.Types);
        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        foreach (var (method, targets, methodSites) in found.Methods)
        {
            var instructions = method.Body.Instructions;
            ImmutableArray<CilInstruction>.Builder? rewritten = null;
            foreach (var (index, typeIndex) in methodSites)
            {
                if (sole[typeIndex] is not { } exact) continue;
                rewritten ??= instructions.ToBuilder();
                rewritten[index] = instructions[index] with { Operand = new CilOperand.ExactType(exact) };
                _comparisons.Fold(instructions, rewritten, index, exact, targets);
            }
            if (rewritten is not null)
            {
                result.Add(method.Method.CanonicalName,
                    _rewrites.Rewrite(method.Body with { Instructions = rewritten.ToImmutable() }));
            }
        }
        return result.ToImmutable();
    }
}
