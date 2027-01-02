// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// The table of what shared arrays convert to with an entry for each added type that one may convert to, or null where none is such a
/// type. The added types come last, for the runtime searches the entries by number and theirs are the highest.
/// </summary>
internal interface ISharedArrayTableExtender
{
    byte[]? Extend(ReadOnlySpan<byte> table, IEnumerable<AppendedType> types, ProgramNumbers numbers);
}
