// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Splitting;

/// <summary>
/// Follows the bodies the compile emits, with the piece's lambdas replaced, from the program's roots. The main module holds
/// exactly those bodies, so what they refer to is what it can run before the piece loads: a method inlined, a call resolved
/// or a test folded on a fact of the whole program is so here too. The analysis takes away only code nothing can run while
/// the piece is not loaded, such as a call on a class only the piece allocates (docs/code-splitting.md).
/// </summary>
internal sealed class BeforeLoadAnalyzer(IProgramReachabilityBuilder settledPrograms, ILazyPieceBodyStubber stubs) : IBeforeLoadAnalyzer
{
    private readonly IProgramReachabilityBuilder _settledPrograms = settledPrograms ??
        throw new ArgumentNullException(nameof(settledPrograms));
    private readonly ILazyPieceBodyStubber _stubs = stubs ?? throw new ArgumentNullException(nameof(stubs));

    public MethodsBeforeLoad Analyze(MetadataCompilationSnapshot metadata, CompilationPreparation preparation, SettledProgram program,
        IReadOnlySet<EntityKey> lambdas, MethodInstanceModel unknown)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(lambdas);
        var bodies = program.Bodies.SetItems(lambdas.SelectMany(lambda => program.Methods[lambda]).Select(lambda =>
            KeyValuePair.Create(lambda.CanonicalName, _stubs.Stub(program.Bodies[lambda.CanonicalName], lambda, unknown))));
        var before = _settledPrograms.Reach(metadata, preparation, bodies).Program;
        return new(before.Methods.Keys.ToHashSet(), before.ConstructedMethods.Keys.ToHashSet(StringComparer.Ordinal));
    }
}
