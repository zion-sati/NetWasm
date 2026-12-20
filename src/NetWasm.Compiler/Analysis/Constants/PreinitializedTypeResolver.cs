// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Constants;

// A static constructor that only stores constants in its own type's static fields, and returns, does nothing a
// program can see but those values: the fields hold them from the start where the static data does, as Native AOT
// preinitializes such a type. Each value must be one its field's storage holds as the constant static field fold
// reads it back (a primitive, an enum, null, or a string literal in a reference field), so the fold and the static
// data agree; a field with initial data of its own keeps the constructor. The values are the constructor's IL, as the
// fold reads it, never a rewritten body.
internal sealed class PreinitializedTypeResolver(
    IMethodRepository methods,
    ITypeRepository types,
    IFieldRepository fields,
    ITypeDefinitionResolver typeDefinitions,
    IStaticConstructorStoreReader stores) : IPreinitializedTypeResolver
{
    public PreinitializedType? Resolve(EntityKey initializer)
    {
        var owner = types.GetTypeDefinition(methods.GetMethod(initializer).DeclaringType);
        var stored = stores.Read(owner);
        if (!stored.Complete) return null;
        var values = ImmutableArray.CreateBuilder<PreinitializedField>(stored.Constants.Count);
        foreach (var (key, value) in stored.Constants.OrderBy(static pair => pair.Key.MetadataToken))
        {
            var field = fields.GetField(key);
            if (!field.InitialData.IsDefaultOrEmpty ||
                StaticFieldConstantLoads.Storage(field.SignatureType, typeDefinitions) is not { } storage ||
                !Holds(storage.Reference, storage.Type, value))
            {
                return null;
            }
            values.Add(new(key, storage.Type, value));
        }
        return new(owner.Key, values.MoveToImmutable());
    }

    private static bool Holds(bool reference, CliTypeIdentity storage, StoredConstant value) =>
        value.Literal is null
            ? StaticFieldConstantLoads.Load(reference, storage, value.Kind, value.Integer, value.Real) is not null
            : reference;
}

// Where preinitialization is off, every type initializer runs: none resolves.
internal sealed class EmptyPreinitializedTypeResolver : IPreinitializedTypeResolver
{
    public static EmptyPreinitializedTypeResolver Instance { get; } = new();

    private EmptyPreinitializedTypeResolver()
    {
    }

    public PreinitializedType? Resolve(EntityKey initializer) => null;
}
