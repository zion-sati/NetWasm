// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ComponentModel.Raw;

public interface IWasmFunctionImportReader
{
    // A core module's function imports, in order and each once, from its type and import sections. Null when the module
    // uses a type form this reader does not model; an import it can model but not accept is an error.
    ImmutableArray<RawCoreFunctionImportSignature>? Read(byte[] coreModule);
}
