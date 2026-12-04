// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

internal sealed class MetadataMethodRepository(
    FrozenDictionary<EntityKey, MethodDefinitionModel> methods,
    IMetadataAvailabilityValidator availability) : IMethodRepository
{
    public MethodDefinitionModel GetMethod(EntityKey key)
    {
        availability.Validate();
        if (methods.TryGetValue(key, out var method)) return method;
        // A loop twin has no metadata row: its definition is made from its method's (LoopTwins).
        return LoopTwins.IsTwin(key) && methods.TryGetValue(LoopTwins.Original(key), out var original) && LoopTwins.Twins(original)
            ? LoopTwins.Definition(original)
            : throw MissingEntity(key);
    }

    private static CompilerException MissingEntity(EntityKey key) => new(
        new CompilerDiagnostic(
            DiagnosticCode.UnsupportedMetadata,
            $"method '{key}' does not exist"));
}
