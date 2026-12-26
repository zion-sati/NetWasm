// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Units;

internal sealed class UnitBodyRewriter : IUnitBodyRewriter
{
    public UnitRewrittenBody Rewrite(ReadOnlySpan<byte> body, ReadOnlySpan<UnitBodyEdit> edits)
    {
        var output = new ArrayBufferWriter<byte>(body.Length + 16);
        var places = ImmutableArray.CreateBuilder<(int, int)>(edits.Length);
        var copied = 0;
        Span<byte> encoded = stackalloc byte[UnitLeb128.MaximumLength];
        foreach (var edit in edits)
        {
            if (edit.Offset < copied || edit.Offset + edit.Length > body.Length)
                throw new ArgumentException("The edits must be the body's, in order.", nameof(edits));
            output.Write(body[copied..edit.Offset]);
            var length = edit.IsSigned
                ? UnitLeb128.WriteSigned(edit.Value, encoded)
                : UnitLeb128.WriteUnsigned(checked((uint)edit.Value), encoded);
            places.Add((output.WrittenCount, length));
            output.Write(encoded[..length]);
            copied = edit.Offset + edit.Length;
        }
        output.Write(body[copied..]);
        return new(output.WrittenSpan.ToArray(), places.MoveToImmutable());
    }
}
