// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// What the code behind a comparison adds is in the program once its type's Type object can exist, and not among the items the method
// was analyzed with, which come before that is known. An edit may leave that code as it is, so its items are kept too.
internal sealed class ComparedCodeRecordingClosureBuilder(IReachabilityClosureBuilder inner, IComparedCodeLedger compared, IDecidedCodeAnalyzer code) :
    IReachabilityClosureBuilder
{
    private readonly IReachabilityClosureBuilder _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IComparedCodeLedger _compared = compared ?? throw new ArgumentNullException(nameof(compared));
    private readonly IDecidedCodeAnalyzer _code = code ?? throw new ArgumentNullException(nameof(code));

    public ReachableProgram Build(MethodDefinitionModel? entryPoint, IEnumerable<ProgramExport> requestedExports,
        ReachabilityRoots? roots = null, ImmutableDictionary<string, CilMethodBody>? rewrittenBodies = null)
    {
        var program = _inner.Build(entryPoint, requestedExports, roots, rewrittenBodies);
        return program with { Items = program.Items.Concat(_compared.Bodies.SelectMany(body => _code.Analyze(body.Method, body.Body).Items)).ToFrozenSet() };
    }
}
