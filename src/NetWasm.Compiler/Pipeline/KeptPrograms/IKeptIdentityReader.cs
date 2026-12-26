// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Reads what the <see cref="IKeptIdentityWriter"/> wrote.</summary>
internal interface IKeptIdentityReader
{
    UnitQueryIdentities Read(KeptProgramReader reader);
}
