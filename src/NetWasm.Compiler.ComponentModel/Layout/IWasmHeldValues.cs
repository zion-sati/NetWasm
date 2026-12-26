// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Layout;

public interface IWasmHeldValues
{
    // Keeps what the innermost loops of the module's functions store at one address in a local as well. With keepsTraps, only
    // where every load outside memory still traps.
    WasmHeldValueResult Hold(byte[] coreModule, bool keepsTraps);
}

// The module and how many values its loops hold; a module with none comes back as it is.
public sealed record WasmHeldValueResult(byte[] Module, int Held);
