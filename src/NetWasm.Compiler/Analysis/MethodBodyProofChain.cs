// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The proof passes that close the managed optimizer, for a body a whole-program reduction rewrote after them: each
// plans from the instructions it is given and rewrites none, so the proofs describe the body that is emitted. The
// bounds proof comes first, as the others add to it, and the proof of initialized static accesses last, as in the
// optimizer: without it a rewritten body checks its type at each access again, even in a loop whose check moved ahead.
internal sealed class MethodBodyProofChain(
    IArrayBoundsCheckEliminator arrayBounds,
    IRepeatedArrayAccessEliminator repeatedAccesses,
    IObjectNullCheckEliminator constructedObjects,
    IByRefNullCheckEliminator byRefNullChecks,
    IIntegerCheckEliminator integerChecks,
    IInitializedStaticAccessProver initializedAccesses) : IMethodBodyProver
{
    private readonly IArrayBoundsCheckEliminator _arrayBounds = arrayBounds ?? throw new ArgumentNullException(nameof(arrayBounds));
    private readonly IRepeatedArrayAccessEliminator _repeatedAccesses = repeatedAccesses ??
        throw new ArgumentNullException(nameof(repeatedAccesses));
    private readonly IObjectNullCheckEliminator _constructedObjects = constructedObjects ??
        throw new ArgumentNullException(nameof(constructedObjects));
    private readonly IByRefNullCheckEliminator _byRefNullChecks = byRefNullChecks ??
        throw new ArgumentNullException(nameof(byRefNullChecks));
    private readonly IIntegerCheckEliminator _integerChecks = integerChecks ?? throw new ArgumentNullException(nameof(integerChecks));
    private readonly IInitializedStaticAccessProver _initializedAccesses = initializedAccesses ??
        throw new ArgumentNullException(nameof(initializedAccesses));

    public CilMethodBody Prove(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return _initializedAccesses.Rewrite(_integerChecks.Rewrite(_byRefNullChecks.Rewrite(_constructedObjects.Rewrite(
            _repeatedAccesses.Rewrite(_arrayBounds.Rewrite(body))))));
    }
}
