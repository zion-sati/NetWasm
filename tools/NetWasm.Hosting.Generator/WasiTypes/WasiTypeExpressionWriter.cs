// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Frozen;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Hosting.Generator.WasiTypes;

/// <summary>Writes a use of a type: its name if a declared interface has it, and otherwise what it is made of.</summary>
internal sealed class WasiTypeExpressionWriter : IWasiTypeExpressionWriter
{
    private static readonly FrozenDictionary<string, string> Primitives = new Dictionary<string, string>
    {
        ["bool"] = "boolean",
        ["s8"] = "number",
        ["u8"] = "number",
        ["s16"] = "number",
        ["u16"] = "number",
        ["s32"] = "number",
        ["u32"] = "number",
        ["s64"] = "bigint",
        ["u64"] = "bigint",
        ["f32"] = "number",
        ["f64"] = "number",
        ["char"] = "string",
        ["string"] = "string",
    }.ToFrozenDictionary(StringComparer.Ordinal);

    private readonly IWasiTypeBodyWriter _bodies;

    public WasiTypeExpressionWriter(IWasiTypeBodyWriter bodies) =>
        _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));

    public string Write(WitTypeReference type, WasiTypeScope scope)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(scope);
        if (type is WitTypeReference.Primitive primitive) return Primitives[primitive.Name];
        var definition = scope.Types[((WitTypeReference.Defined)type).Id];
        return definition.Name is { } name && definition.OwnerInterface is { } owner
            && scope.Interfaces.TryGetValue(owner, out var declared)
                ? $"{declared}.{WitTypeScriptName.Pascal(name)}"
                : _bodies.Write(definition, scope, this);
    }
}
