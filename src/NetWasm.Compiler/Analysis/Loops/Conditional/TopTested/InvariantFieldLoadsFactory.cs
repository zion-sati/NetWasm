// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional.TopTested;

internal sealed class InvariantFieldLoadsFactory(IFieldRepository repository) : IInvariantFieldLoadsFactory
{
    private readonly IFieldRepository _repository = repository ?? throw new ArgumentNullException(nameof(repository));

    public IInvariantFieldLoads Create(ImmutableArray<CliValueKind> methodLocals, int nextLocal) =>
        new InvariantFieldLoads(methodLocals, nextLocal, _repository);
}
