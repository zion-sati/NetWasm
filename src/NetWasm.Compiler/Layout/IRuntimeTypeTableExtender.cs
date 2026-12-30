// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Layout;

internal interface IRuntimeTypeTableExtender
{
    // The table given its place in memory with the zeros after it, with the edit in it. Null where the place has no room for them or holds no
    // table the encoder writes.
    ImmutableArray<byte>? Extend(ReadOnlySpan<byte> place, RuntimeTypeTableForm form, RuntimeTypeTableEdit edit);
}
