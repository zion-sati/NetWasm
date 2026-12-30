// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

// The constants that take the place of loads of the type's read-only fields (ConstantStaticFieldRewriter). What it stores in another
// field no caller holds. A class that the user gave a static constructor also has to run it where such a load no longer does.
internal sealed class ConstructorStoreFactReader(IStaticConstructorStoreReader stores, ITypeRepository types, IFieldRepository fields) : ICalleeFactReader
{
    private readonly IStaticConstructorStoreReader _stores = stores ?? throw new ArgumentNullException(nameof(stores));
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public string? Read(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (method.Definition.Name != ".cctor") return null;
        var owner = _types.GetTypeDefinition(method.Definition.DeclaringType);
        var stored = _stores.Read(owner);
        var held = owner.Fields.Where(field => _fields.GetField(field) is { IsStatic: true, IsInitOnly: true }).OrderBy(static field => field.MetadataToken)
            .Select(field => Value(field, stored)).OfType<string>().ToList();
        if (held.Count == 0) return null;
        if (!owner.IsBeforeFieldInit) held.Add(stored.Complete ? "complete" : "more");
        return string.Join('\n', held);
    }

    // A literal comes last with its length, so that no text in it reads as another field's store.
    private static string? Value(EntityKey field, StaticConstructorStores stored) =>
        stored.Constants.TryGetValue(field, out var value)
            ? string.Create(CultureInfo.InvariantCulture,
                $"{field.MetadataToken:x8} {value.Kind} {value.Integer} {BitConverter.DoubleToInt64Bits(value.Real)} {value.Literal?.Length ?? -1} {value.Literal}")
            : stored.Complete || stored.ZeroFields.Contains(field) ? string.Create(CultureInfo.InvariantCulture, $"{field.MetadataToken:x8} zero") : null;
}
