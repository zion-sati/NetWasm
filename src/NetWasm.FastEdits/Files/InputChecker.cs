// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.IO;

namespace NetWasm.FastEdits.Files;

internal sealed class InputChecker(IFileStateReader files) : IInputChecker
{
    private readonly IFileStateReader _files = files ?? throw new ArgumentNullException(nameof(files));

    public void Check(IReadOnlyDictionary<string, FileState> inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        foreach (var (path, state) in inputs)
        {
            if (state == FileState.Missing)
            {
                if (Path.Exists(path)) throw new BuildNeededException($"{path} is there now.");
                continue;
            }
            if (_files.Read(path) is not { } now) throw new BuildNeededException($"{path} is gone.");
            if (now != state) throw new BuildNeededException($"{path} changed.");
        }
    }
}
