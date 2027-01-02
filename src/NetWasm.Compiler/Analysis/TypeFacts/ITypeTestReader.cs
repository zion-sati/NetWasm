// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeFacts;

internal interface ITypeTestReader
{
    // The closed type an isinst or castclass tests its object for, or an unbox.any of a reference type, which casts as
    // castclass does; null for any other instruction.
    CliTypeIdentity? Read(CilInstruction instruction);
}
