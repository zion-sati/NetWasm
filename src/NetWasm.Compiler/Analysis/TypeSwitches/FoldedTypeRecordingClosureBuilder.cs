// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// Keeps the types the compile folded among the program's items: an edit's compile analyzes only what the edit changed, and must
// know what the rest of the program was cut for.
internal sealed class FoldedTypeRecordingClosureBuilder(IReachabilityClosureBuilder inner, IFoldedTypeLedger folded, IProgramItemHasher hasher) :
    IReachabilityClosureBuilder
{
    private readonly IReachabilityClosureBuilder _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IFoldedTypeLedger _folded = folded ?? throw new ArgumentNullException(nameof(folded));
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public ReachableProgram Build(MethodDefinitionModel? entryPoint, IEnumerable<ProgramExport> requestedExports,
        ReachabilityRoots? roots = null, ImmutableDictionary<string, CilMethodBody>? rewrittenBodies = null)
    {
        var program = _inner.Build(entryPoint, requestedExports, roots, rewrittenBodies);
        return program with { Items = program.Items.Concat(_folded.Types.Select(type => _hasher.Hash(ProgramItemKinds.FoldedTypes, type))).ToFrozenSet() };
    }
}
