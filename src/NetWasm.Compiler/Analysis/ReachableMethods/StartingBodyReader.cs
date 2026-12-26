// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ReachableMethods;

// The body a whole-program reduction rewrote, or the method's own folded by the specializer, whose first rule validates the
// original method's stacks, so its folding cannot conceal invalid ones. A rewritten body plans its proofs again for the
// instructions it now has; one optimized again drops its first optimization's proofs: the rules that renumber instructions
// (ConstantShuffleRewriter, ConditionalSelectRewriter and the others) run only on a body without them, and the pipeline
// proves the final instructions again at its end.
internal sealed class StartingBodyReader(
    IMethodBodyReader methodBodies,
    IMethodSpecializer specializer,
    IReoptimizationClassifier reoptimization) : IStartingBodyReader
{
    private readonly IMethodBodyReader _methodBodies = methodBodies ?? throw new ArgumentNullException(nameof(methodBodies));
    private readonly IMethodSpecializer _specializer = specializer ?? throw new ArgumentNullException(nameof(specializer));
    private readonly IReoptimizationClassifier _reoptimization = reoptimization ?? throw new ArgumentNullException(nameof(reoptimization));

    public StartingBody Read(ReachableMethodRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var body = request.RewrittenBody ?? _specializer.Rewrite(_methodBodies.ReadMethodBody(request.Method) with
        {
            MethodInstance = request.Method,
        });
        var optimizedAgain = request is { RewrittenBody: not null, IsSettled: false } && _reoptimization.Needs(body);
        return new(optimizedAgain ? body with { ArrayBoundsProof = null, IntegerCheckProof = null, ArrayStoreProof = null } : body,
            optimizedAgain);
    }
}
