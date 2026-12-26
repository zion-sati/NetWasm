// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

public interface IWasmOffsetSectionGuard
{
    // Rejects a module holding a custom section whose contents refer to code offsets (debug information, code metadata,
    // a source map), which an edit of the final code would move. customSections: where each custom section starts.
    void Check(byte[] coreModule, IReadOnlyList<WasmMergeRange> customSections);
}
