// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FreshObjects;

internal interface IFreshFieldLoadFinder
{
    // The reads of a fresh object's field whose value a load can give instead, by offset.
    IReadOnlyDictionary<int, FreshFieldLoad> Find(CilMethodBody body);
}
