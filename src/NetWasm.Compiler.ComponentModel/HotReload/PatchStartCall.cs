// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ComponentModel.HotReload;

/// <summary>A call a patch makes as it starts, of a function by its index in the application's module, which returns nothing.</summary>
public sealed record PatchStartCall(int Function, ImmutableArray<PatchStartArgument> Arguments);

/// <summary>A number, or an address, which has 64 bits in a program whose memory does.</summary>
public readonly record struct PatchStartArgument(int Value, bool IsAddress = false);
