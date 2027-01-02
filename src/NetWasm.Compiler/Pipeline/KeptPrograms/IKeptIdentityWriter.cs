// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>
/// Writes what the program's bodies name. A compile that reads none of them asks the units' recorded questions about these.
/// </summary>
internal interface IKeptIdentityWriter
{
    void Write(UnitQueryIdentities identities, KeptProgramWriter writer);
}
