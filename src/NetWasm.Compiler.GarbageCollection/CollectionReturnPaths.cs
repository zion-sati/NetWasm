// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.GarbageCollection;

// The offsets of a method's instructions after which it can return, and whether some point that raises reaches a
// handler from which it returns.
public sealed record CollectionReturnPaths(InstructionOffsetSet ReturningOffsets, bool ReturnsAfterRaising);
