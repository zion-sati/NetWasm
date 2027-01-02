// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ComponentModel.HotReload;

/// <summary>A running module with an edit in it, and the functions the edit changed or added, in index order.</summary>
public sealed record RunningModule(byte[] Bytes, ImmutableArray<int> Changed);
