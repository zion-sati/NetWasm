// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Tests;

// For emitters whose field lookups are disabled in a test.
internal sealed class UnusedFieldRepository : IFieldRepository
{
    public FieldDefinitionModel GetField(EntityKey key) =>
        throw new InvalidOperationException("This test does not read field definitions.");
}
