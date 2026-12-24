// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal interface IStaticDataRoomReader
{
    // The bytes a static's initial data holds from its address on, which ldsflda pushes; null for any other instruction.
    int? Read(CilInstruction instruction);
}
