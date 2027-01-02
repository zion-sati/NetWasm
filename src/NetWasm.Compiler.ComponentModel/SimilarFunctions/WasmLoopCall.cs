// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

// A direct call that runs on every turn of a loop: where it stands, and the bytes of the innermost loop around it.
public readonly record struct WasmLoopCall(int Offset, int LoopLength);
