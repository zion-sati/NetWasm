// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// What an exception group walk has still to enumerate: a group, or a sequence whose groups are to be enumerated.
internal readonly record struct ExceptionGroupWork(StructuredExceptionGroupId Group, StructuredSequence? Sequence)
{
    public static ExceptionGroupWork OfGroup(StructuredExceptionGroupId group) => new(group, null);

    public static ExceptionGroupWork OfSequence(StructuredSequence sequence) => new(default, sequence);
}
