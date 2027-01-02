// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// An instruction and, where it branches, the place it goes to.
internal readonly record struct LabeledInstruction(CilInstruction Instruction, CodeLabel? Target = null);
