// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeNames;

internal interface IKnownTypeObjectReader
{
    // The type whose System.Type object the instruction pushes, when it is one type with no generic parameters.
    CliTypeIdentity? Read(CilInstruction instruction);
}
