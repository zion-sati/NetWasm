// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

public interface IWasmForwardingBodyWriter
{
    // The body of a copy that calls the shared function; slot is null where the shared body needs none.
    byte[] Write(byte[] coreModule, WasmSharedFunction merged, WasmFunctionCopy copy, uint? slot, uint sharedFunction);
}
