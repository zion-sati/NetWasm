// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;

// The bytes of an aggregate that a field access reads or writes.
internal sealed record AggregateFieldProjection(int ByteOffset, int Size, CliValueKind StackKind);

internal interface IAggregateFieldProjectionReader
{
    // The lanes a field operand reads or writes of an aggregate; null when it is not a whole int or long of it.
    AggregateFieldProjection? Read(CliTypeIdentity aggregate, CilOperand operand);
}
