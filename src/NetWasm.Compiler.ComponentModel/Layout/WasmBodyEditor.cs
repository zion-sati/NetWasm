// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

internal static class WasmBodyEditor
{
    // The body with the edits made, which come in body order and do not overlap.
    public static byte[] Apply(byte[] coreModule, WasmMergeRange body, IReadOnlyList<WasmBodyEdit> edits)
    {
        var written = new WasmMergeSink(body.Length + edits.Count * 2);
        var at = body.Start;
        foreach (var edit in edits)
        {
            written.Write(coreModule.AsSpan(at, edit.Offset - at));
            written.Write(edit.Inserted);
            at = edit.Offset + edit.Removed;
        }
        written.Write(coreModule.AsSpan(at, body.Start + body.Length - at));
        return written.ToArray();
    }
}
