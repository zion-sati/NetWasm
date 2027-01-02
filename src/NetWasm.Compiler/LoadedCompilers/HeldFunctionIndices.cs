// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>The function indices of a kept compile, and the bytes they were decoded from.</summary>
internal sealed record HeldFunctionIndices(byte[] Bytes, UnitFunctionIndices Decoded);
