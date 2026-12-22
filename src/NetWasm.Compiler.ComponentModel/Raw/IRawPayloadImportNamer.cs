// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Raw;

public interface IRawPayloadImportNamer
{
    // The name a stream or future built-in is imported by.
    string Name(RawWitImportDeclaration.Payload payload);
}
