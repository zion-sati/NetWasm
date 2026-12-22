// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

// An instruction of the method being written; the caller's own branches are remapped once every offset is known.
internal sealed record PendingInstruction(CilInstruction Instruction, bool RemapCallerBranch);
