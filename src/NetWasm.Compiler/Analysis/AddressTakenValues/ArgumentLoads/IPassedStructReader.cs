// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;

internal interface IPassedStructReader
{
    // The type of the struct local or argument the instruction loads whole, where a call takes such a struct by its fields; or null.
    CliTypeIdentity? Read(CilMethodBody body, CilInstruction instruction);
}
