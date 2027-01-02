// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class HeldCompileKeeper(HeldCompileSlot slot, IKeptCompileIdReader ids, IUnusedMemoryReleaser memory) : IHeldCompileKeeper
{
    private readonly HeldCompileSlot _slot = slot ?? throw new ArgumentNullException(nameof(slot));
    private readonly IKeptCompileIdReader _ids = ids ?? throw new ArgumentNullException(nameof(ids));
    private readonly IUnusedMemoryReleaser _memory = memory ?? throw new ArgumentNullException(nameof(memory));

    public void Hold(string directory, Func<HeldCompile?> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        if (_ids.Read(directory) is not { } kept || kept == _slot.Read) return;
        _slot.Read = kept;
        _slot.Compile = null;
        try
        {
            _slot.Compile = read();
        }
        // A build is writing the assemblies already. Its edit is read from the disk, as a new nwc reads it.
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or BadImageFormatException or CompilerException)
        {
        }
        _memory.Release();
    }
}
