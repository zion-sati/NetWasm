// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// Every layout a hot-reload build's compile made, as encoded answers by query (UnitAnswerCodec): an edit asks about types
/// and fields no unit's emission did. With them is what the methods without a unit asked. Other builds keep none.
/// </summary>
internal sealed record UnitKeptLayouts(IReadOnlyDictionary<(UnitQueryKind Kind, string Key), ReadOnlyMemory<byte>> Answers)
{
    public static UnitKeptLayouts None { get; } =
        new(ImmutableDictionary<(UnitQueryKind Kind, string Key), ReadOnlyMemory<byte>>.Empty);
}
