// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Inputs;

/// <summary>Fingerprints everything of an assembly but its method bodies and the references they use.</summary>
internal interface IAssemblyShapeFingerprinter
{
    InputFingerprint Fingerprint(ManagedAssembly assembly, IEntityFingerprinter entities);
}
