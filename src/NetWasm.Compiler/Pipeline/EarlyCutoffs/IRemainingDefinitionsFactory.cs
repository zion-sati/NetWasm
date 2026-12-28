// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IRemainingDefinitionsFactory
{
    // The definitions of an edited program for what the last compile left, which may name one that the edit removed.
    (IMethodRepository Methods, IFieldRepository Fields) Create(IMethodRepository methods, IFieldRepository fields, IReadOnlyDictionary<EntityKey, RemovedDefinition> removed);
}
