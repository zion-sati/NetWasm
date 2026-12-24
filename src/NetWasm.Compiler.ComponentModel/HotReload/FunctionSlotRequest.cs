// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ComponentModel.HotReload;

/// <summary>
/// A compiled application module and the functions a patch may replace, as indices of the module's function space.
/// </summary>
public sealed record FunctionSlotRequest(byte[] Module, ImmutableArray<int> SlottedFunctions);
