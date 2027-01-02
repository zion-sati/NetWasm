// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>The names a program can read of its types, and the method of its core library that gives a running one more of them.</summary>
internal sealed record ProgramTypeNames(EntityKey Receiver, ImmutableArray<RuntimeTypeSymbol> Types);
