// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Units;

// The fields of an answer that names none, as those about layouts do.
internal sealed class NoFields : IFieldRepository
{
    public FieldDefinitionModel GetField(EntityKey key) => throw new InvalidOperationException($"The answer names a field, {key}, and none was expected.");
}
