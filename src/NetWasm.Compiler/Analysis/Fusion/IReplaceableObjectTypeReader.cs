// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IReplaceableObjectTypeReader
{
    // The type of the object the instruction makes, where locals can replace it, or null.
    CliTypeIdentity? Read(CilInstruction instruction);
}
