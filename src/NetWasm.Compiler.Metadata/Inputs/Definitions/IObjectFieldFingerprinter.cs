// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal interface IObjectFieldFingerprinter
{
    // A definition's shape with, for a type, the fields its objects hold.
    InputFingerprint Fingerprint(ManagedAssembly assembly, EntityHandle definition, InputFingerprint shape);
}
