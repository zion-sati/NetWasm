// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.HotReload;

/// <summary>
/// An application module as an edit left it, before it was given its function table, and what of it the running program
/// lacks: the functions the edit wrote, as indices of the module's function space, and the static data it added.
/// </summary>
public sealed record PatchModuleRequest(byte[] Module, ImmutableArray<int> Functions, ImmutableArray<DataSegment> Data);
