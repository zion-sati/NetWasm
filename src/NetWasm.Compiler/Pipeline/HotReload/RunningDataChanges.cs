// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// What an edit makes of a program's static data: every difference, for the module a new start runs, and those a program that
/// runs takes, which keeps what it has stored since it started.
/// </summary>
internal sealed record RunningDataChanges(ImmutableArray<DataSegment> Module, ImmutableArray<DataSegment> Patch);
