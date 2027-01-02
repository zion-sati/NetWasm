// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ComponentModel.HotReload;

/// <summary>
/// A compiled application module and the functions a patch may replace, as indices of the module's function space, and the
/// slots left empty for the functions patches add.
/// </summary>
public sealed record FunctionSlotRequest(byte[] Module, ImmutableArray<int> SlottedFunctions, int ReservedSlots);
