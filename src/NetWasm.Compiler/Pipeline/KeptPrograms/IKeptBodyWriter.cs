// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Writes the CIL the analysis left a method with, apart from its facts and the proofs, which are made again.</summary>
internal interface IKeptBodyWriter
{
    void Write(CilMethodBody body, KeptProgramWriter writer);
}
