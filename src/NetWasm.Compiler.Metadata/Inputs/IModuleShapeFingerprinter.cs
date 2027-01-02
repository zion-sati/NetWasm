// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Inputs;

internal interface IModuleShapeFingerprinter
{
    // An assembly outside its definitions and references: its identity, what it forwards and embeds, and the rows of
    // references a compile knows them by.
    InputFingerprint Fingerprint(ManagedAssembly assembly, ShapeHash hash);
}
