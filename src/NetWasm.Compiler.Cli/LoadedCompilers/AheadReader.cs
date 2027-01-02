// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class AheadReader(IHeldCompileKeeper compiles, Func<NwcArguments, HeldCompile?> read) : IAheadReader
{
    private readonly IHeldCompileKeeper _compiles = compiles ?? throw new ArgumentNullException(nameof(compiles));
    private readonly Func<NwcArguments, HeldCompile?> _read = read ?? throw new ArgumentNullException(nameof(read));

    public void Read(NwcArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (CompileCliOptions.Parse(arguments).IntermediateDirectory is { } directory) _compiles.Hold(directory, () => _read(arguments));
    }
}
