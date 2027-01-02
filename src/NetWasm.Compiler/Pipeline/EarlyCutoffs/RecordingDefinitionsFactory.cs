// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class RecordingDefinitionsFactory : IRecordingDefinitionsFactory
{
    public (IMethodRepository Methods, IFieldRepository Fields) Create(IMethodRepository methods, IFieldRepository fields, ISet<EntityKey> asked) =>
        (new RecordingMethodRepository(methods, asked), new RecordingFieldRepository(fields, asked));
}
