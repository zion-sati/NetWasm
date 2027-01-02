// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IReplaceableClassReader
{
    // The constructor of a newobj whose class lets locals stand for its objects; null for any other instruction.
    MethodInstanceModel? Read(CilInstruction instruction);
}
