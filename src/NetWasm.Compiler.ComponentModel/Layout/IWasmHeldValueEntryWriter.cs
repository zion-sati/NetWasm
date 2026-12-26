// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Layout;

// Writes the code that gives a held value's local its first value in front of a loop.
public interface IWasmHeldValueEntryWriter
{
    byte[] Write(WasmHeldValueEntry entry);
}

// The code that computes the base address, the load's own bytes and access, the local that takes the value, what guards
// the load, and a local for the base, which only a guard needs.
public sealed record WasmHeldValueEntry(
    byte[] Base, byte[] Load, WasmMemoryAccess Access, uint Value, WasmHeldValueGuard Guard, uint Address);
