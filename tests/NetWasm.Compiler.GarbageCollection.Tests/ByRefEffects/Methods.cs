// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Tests.ByRefEffects;

// The methods a test's body calls, by token.
internal sealed class Methods(params MethodDefinitionModel[] methods) : ITypeRepository, IFieldRepository, IMethodRepository
{
    public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(key, "Tests", "Type", key == ByRefFixtures.PairKey, [], []);

    public FieldDefinitionModel GetField(EntityKey key) => throw new InvalidOperationException();

    public MethodDefinitionModel GetMethod(EntityKey key) => methods.Single(method => method.Key == key);
}
