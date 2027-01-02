// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Inputs;

internal interface IAssemblyEntityFingerprinterFactory
{
    // Fingerprints what the assembly's code and definitions name by the tokens and names the compiler knows them by.
    IEntityFingerprinter Create(ManagedAssembly assembly);
}
