// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ComponentModel.Raw;

/// <summary>A canonical value's size, alignment and, for records and tuples, field offsets.</summary>
internal sealed record RawAdapterValueLayout(
    int Size,
    int Alignment,
    ImmutableArray<int> FieldOffsets,
    int DiscriminantSize = 0,
    int PayloadOffset = 0);
