// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>What an edit wrote into the last compile's module: functions, by index, and static data.</summary>
internal sealed record PatchContent(ImmutableArray<int> Functions, ImmutableArray<DataSegment> Data);
