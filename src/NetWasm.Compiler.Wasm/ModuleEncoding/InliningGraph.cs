// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.ModuleEncoding;

/// <summary>
/// The calls among a module's defined functions that Binaryen inlines, by the functions' index among the definitions:
/// every call of a function hinted to inline (IsAggressiveInlining), and the one call of a function called once and
/// never taken as a value (ref.func), unless the function is hinted never to inline (IsNoInlining). CalleesFirst lists
/// every function once, after the functions it inlines; a call that closes a cycle back to a function still being
/// visited is left out. SingleCaller marks the functions inlined by their one call alone, with no hint of either kind.
/// </summary>
internal sealed record InliningGraph(ImmutableArray<InliningGraphNode> CalleesFirst, ImmutableArray<bool> SingleCaller);

// A function and the functions Binaryen inlines into it, a hinted function once for each call.
internal sealed record InliningGraphNode(int Function, ImmutableArray<int> Inlined);
