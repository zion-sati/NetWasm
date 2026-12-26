// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.Keeping;

internal sealed class KeptCompileWriter(IUnitKeptCompileCommitter compiles, IKeepObstacleReader obstacles, IKeptCompileDropper dropper) : IKeptCompileWriter
{
    private readonly IUnitKeptCompileCommitter _compiles = compiles ?? throw new ArgumentNullException(nameof(compiles));
    private readonly IKeepObstacleReader _obstacles = obstacles ?? throw new ArgumentNullException(nameof(obstacles));
    private readonly IKeptCompileDropper _dropper = dropper ?? throw new ArgumentNullException(nameof(dropper));

    public void Write(string directory, Func<UnitKeptCompile> compile)
    {
        ArgumentNullException.ThrowIfNull(compile);
        try
        {
            _compiles.Commit(directory, compile());
        }
        catch (Exception exception) when (_obstacles.Read(exception) is { } obstacle)
        {
            _dropper.Drop(directory, obstacle);
        }
    }
}
