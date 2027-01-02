// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal enum KeptOperandKind
{
    None,
    Entity,
    Method,
    Type,
    ExactType,
    Text,
    CallSite,
    SpanData,
    Int32,
    Int64,
    Float32,
    Float64,
    Index,
    Branch,
    Field,
    NeverRuns,
    Conversion,
    ArrayData,
    Vector,
}
