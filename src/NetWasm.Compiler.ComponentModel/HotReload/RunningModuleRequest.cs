// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.HotReload;

/// <summary>
/// The module a program runs, and the one an edit of it compiled to: Functions has each compiled function's index in the
/// running module, those after its last for the functions it lacks. Data is what the edit writes.
/// </summary>
public sealed record RunningModuleRequest(byte[] Running, byte[] Compiled, ImmutableDictionary<int, int> Functions, ImmutableArray<DataSegment> Data);
