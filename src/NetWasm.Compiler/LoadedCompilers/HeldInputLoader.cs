// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>
/// The inputs that are held, if the compile kept in the directory is still the one they are of, and those on the disk otherwise.
/// </summary>
internal sealed class HeldInputLoader(HeldInputs held, ICompilationInputLoader files, IKeptCompileIdReader ids) : ICompilationInputLoader
{
    private readonly HeldInputs _held = held ?? throw new ArgumentNullException(nameof(held));
    private readonly ICompilationInputLoader _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IKeptCompileIdReader _ids = ids ?? throw new ArgumentNullException(nameof(ids));

    public LastCompilationInputs? Load(string directory)
    {
        if (_held.Last is { } last && last.Directory == directory && _ids.Read(directory) == last.Compile) return last;
        // Another nwc has kept a compile since. These are never read again.
        _held.Last = null;
        return _files.Load(directory);
    }
}
