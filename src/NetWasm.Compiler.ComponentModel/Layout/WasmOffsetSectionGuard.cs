// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

public sealed class WasmOffsetSectionGuard : IWasmOffsetSectionGuard
{
    public void Check(byte[] coreModule, IReadOnlyList<WasmMergeRange> customSections)
    {
        foreach (var section in customSections)
        {
            var at = section.Start;
            var name = WasmMergeRead.Name(coreModule, ref at);
            if (name.StartsWith(".debug_", StringComparison.Ordinal) ||
                name.StartsWith("metadata.code.", StringComparison.Ordinal) || name == "sourceMappingURL")
            {
                throw WasmMergeRead.Invalid(
                    $"a core module holds the '{name}' section, whose code offsets an edit of the final code would move");
            }
        }
    }
}
