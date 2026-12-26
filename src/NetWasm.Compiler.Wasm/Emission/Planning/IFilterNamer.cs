// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal interface IFilterNamer
{
    // The name an edit's compile finds the method's filter at the offset by.
    string Name(StructuredMethodEmission method, int filterOffset);
}
