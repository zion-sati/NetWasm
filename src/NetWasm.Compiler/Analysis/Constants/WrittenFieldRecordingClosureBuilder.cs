// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Constants;

// Records, on the settled program, the fields (static and instance) its reachable code writes, and the instance fields'
// writes told apart by instantiation: the sets the static and instance unwritten-field folds folded every other field's
// loads by, since the reductions stop at the round that changes nothing.
internal sealed class WrittenFieldRecordingClosureBuilder(
    IReachabilityClosureBuilder inner,
    IFieldWriteCollector writes,
    IInstantiationFieldWriteCollector instanceWrites) : IReachabilityClosureBuilder
{
    private readonly IReachabilityClosureBuilder _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IFieldWriteCollector _writes = writes ?? throw new ArgumentNullException(nameof(writes));
    private readonly IInstantiationFieldWriteCollector _instanceWrites =
        instanceWrites ?? throw new ArgumentNullException(nameof(instanceWrites));

    public ReachableProgram Build(MethodDefinitionModel? entryPoint, IEnumerable<ProgramExport> requestedExports,
        ReachabilityRoots? roots = null, ImmutableDictionary<string, CilMethodBody>? rewrittenBodies = null)
    {
        roots ??= ReachabilityRoots.Empty;
        var program = _inner.Build(entryPoint, requestedExports, roots, rewrittenBodies);
        return program with { FieldWrites = new(_writes.Collect(program, roots), _instanceWrites.Collect(program, roots)) };
    }
}
