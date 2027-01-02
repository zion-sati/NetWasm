// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

/// <summary>A struct's field: the local that holds the struct's or its box's address, and how far from it the field is.</summary>
internal readonly record struct StructFieldAddress(int Local, int Offset);
