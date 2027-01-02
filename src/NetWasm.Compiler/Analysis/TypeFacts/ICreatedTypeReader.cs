// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeFacts;

internal interface ICreatedTypeReader
{
    // The exact class of the object the instruction creates; null where it creates none, or the class is not known.
    CliTypeIdentity? Read(CilMethodBody body, CilInstruction instruction);
}
