// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Elementwise;

// What would make a vector iteration compute something else than its scalar iterations, known only at run time.
internal abstract record ElementwiseHazard;

// The arrays First and Second push are one object.
internal sealed record SameArrayHazard(CilInstruction First, CilInstruction Second) : ElementwiseHazard;

// A stored element and another accessed at the same counter, at least one of them a span's, lie less than a vector
// apart: Stored's first element and Accessed's, and Distance elements on from there. At the very same address they are
// a hazard too unless MayCoincide.
internal sealed record OverlapHazard(ElementwiseBase Stored, ElementwiseBase Accessed, int Distance, bool MayCoincide) :
    ElementwiseHazard;

// The array or, IsSpan, the span's reference that Load pushes, over elements of Type.
internal sealed record ElementwiseBase(CilInstruction Load, CliTypeIdentity Type, bool IsSpan);
