// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

public interface IWasmCodeSectionRebuilder
{
    // The module with its code section rewritten from the bodies, each the one given or, where null, the original at the
    // same index; every other section is copied as it is.
    byte[] Rebuild(byte[] coreModule, IReadOnlyList<WasmMergeRange> original, IReadOnlyList<byte[]?> bodies);
}
