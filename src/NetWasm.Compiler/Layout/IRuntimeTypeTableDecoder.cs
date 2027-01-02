// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Layout;

internal interface IRuntimeTypeTableDecoder
{
    // What an encoder of the form wrote a table from, up to what the table leaves out: encoded again, it gives the same bytes.
    RuntimeTypeTableRequest Decode(ReadOnlySpan<byte> table, RuntimeTypeTableForm form);
}
