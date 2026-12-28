// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// The definitions for what must not ask for one.
internal sealed class UnaskedDefinitions : ITypeRepository, IFieldRepository
{
    public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new InvalidOperationException();

    public FieldDefinitionModel GetField(EntityKey key) => throw new InvalidOperationException();
}
