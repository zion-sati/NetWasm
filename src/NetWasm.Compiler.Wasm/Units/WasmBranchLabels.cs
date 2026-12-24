// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>The labels a branch instruction encodes.</summary>
internal static class WasmBranchLabels
{
    // Adds the labels the branch at position names to labels: br's, br_if's, br_on_null's and br_on_non_null's one, and
    // br_table's targets and then its default.
    public static void Read(ReadOnlySpan<byte> body, int position, List<uint> labels)
    {
        ArgumentNullException.ThrowIfNull(labels);
        var reader = new WasmBodyReader(body);
        reader.Seek(position);
        switch (reader.Byte())
        {
            case 0x0C: // br
            case 0x0D: // br_if
            case 0xD5: // br_on_null
            case 0xD6: // br_on_non_null
                labels.Add(reader.Unsigned());
                return;
            case 0x0E: // br_table
                {
                    var count = reader.Unsigned();
                    for (var label = 0u; label <= count; label++) labels.Add(reader.Unsigned());
                    return;
                }
            default:
                throw new ArgumentException($"The instruction at byte {position} is no branch.", nameof(position));
        }
    }
}
