// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.HotReload;

// The one memory of an application module, its own or imported, and the width of its addresses.
internal readonly record struct SingleMemory(bool Is64)
{
    private const byte MemoryKind = 2, Addresses64 = 0x04;

    public static SingleMemory Of(WasmMergeModule module)
    {
        var imported = module.ImportsOfKind[MemoryKind];
        if (imported.Count + module.Memories.Count != 1)
            throw WasmMergeRead.Invalid("a hot-reload build needs a module with exactly one memory");
        var limits = imported.Count == 1 ? module.Imports[imported[0]].Descriptor : module.Memories[0];
        return new((module.Bytes[limits.Start] & Addresses64) != 0);
    }
}
