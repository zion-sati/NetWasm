// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Elementwise;

// Array[counter + Offset] = Value, or, with Span, the element at the counter plus Offset of the span whose reference
// Array pushes.
internal sealed record Store(CilInstruction Array, int Offset, CliTypeIdentity Type, ElementwiseNode Value, SpanIndexer? Span = null);

// Local = Local Operation Value.
internal sealed record Fold(int Local, CilOperation Operation, ElementwiseNode Value);

// The check that the counter plus Offset, unsigned, lies below Length.
internal sealed record Check(int Offset, CilInstruction Length);

// The element stores, folds, counter copies, element copies and span index
// checks of a loop body, and the locals that hold some other value of their
// iteration, each written once ahead of its reads.
internal sealed record ElementwiseBody(
    List<Store> Stores,
    List<Fold> Folds,
    Dictionary<int, Linear> Aliases,
    Dictionary<int, Element> Copies,
    List<Check> Checks,
    Dictionary<int, ElementwiseNode> Values);
