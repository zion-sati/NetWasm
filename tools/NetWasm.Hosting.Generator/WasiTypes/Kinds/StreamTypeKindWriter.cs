// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Text.Json;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Hosting.Generator.WasiTypes.Kinds;

/// <summary>A stream of bytes crosses in chunks, and any other an item at a time.</summary>
internal sealed class StreamTypeKindWriter : IWasiTypeKindWriter
{
    private static readonly WitTypeReference Byte = new WitTypeReference.Primitive("u8");

    public string Write(JsonElement definition, WasiTypeScope scope, IWasiTypeExpressionWriter types)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(types);
        var item = WitTypeElement.Decode(definition);
        var bytes = item == Byte;
        if (!scope.Given) return $"Source<{(bytes ? "ByteChunk" : types.Write(item, scope))}>";
        var given = bytes ? "Uint8Array" : types.Write(item, scope);
        return scope.WholeStreams ? $"Iterable<{given}> & AsyncIterable<{given}>" : $"AsyncIterable<{given}>";
    }
}
