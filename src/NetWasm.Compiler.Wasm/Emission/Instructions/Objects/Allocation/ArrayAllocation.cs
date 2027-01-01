// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;

// An array to allocate: its type's id, its elements' type's id and size, and whether the elements are references.
internal readonly record struct ArrayAllocation(ProgramNumber TypeId, ProgramNumber ElementTypeId, int ElementSize, bool HoldsReferences);
