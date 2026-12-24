// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

internal enum ExceptionZoneKind
{
    Try,
    Filter,
    Catch,
    Finally,
    Fault,
}

// One try, filter or handler range of a method: its kind, its offsets, and which clause and part of it this is.
internal readonly record struct ExceptionZone(
    ExceptionZoneKind Kind,
    int Start,
    int End,
    int Identity,
    int Part);
