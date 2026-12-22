// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;

// The body being rewritten with the analyses every call in it reads.
internal sealed record CompositeFormatScan(
    CilMethodBody Body, ValidatedControlFlowGraph Validated, StackSlotOrigins Origins);

// Where an argument is read: the instruction and the slot of its stack, and the instruction that reads it.
internal readonly record struct CompositeFormatSource(int Offset, int Slot, int Reader);

// A call's format slot, where its arguments are read, and the instructions that only build a params array.
internal sealed record CompositeFormatSources(
    int FormatSlot, ImmutableArray<CompositeFormatSource> Arguments, ImmutableArray<int> Removed);

// A constant format the call alone reads: the instruction that loads it, its encoding, and the arguments that a hole
// gives an item format, and one other than hexadecimal.
internal sealed record ConstantFormat(int Producer, string Encoded, uint ItemFormatted, uint OtherThanHex);

// What the rewritten call passes: each argument's type and hole type, and the box it no longer needs.
internal sealed record CompositeFormatArguments(
    ImmutableArray<CliTypeIdentity> Types, ImmutableArray<CliTypeIdentity> Holes, ImmutableArray<int?> BoxOf);
