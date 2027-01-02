// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class RemainingDefinitionsFactory : IRemainingDefinitionsFactory
{
    public (IMethodRepository Methods, IFieldRepository Fields) Create(IMethodRepository methods, IFieldRepository fields, IReadOnlyDictionary<EntityKey, RemovedDefinition> removed) =>
        (new RemainingMethodRepository(methods, removed), new RemainingFieldRepository(fields, removed));
}
