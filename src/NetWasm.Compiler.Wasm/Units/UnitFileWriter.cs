// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using System.IO;

namespace NetWasm.Compiler.Wasm.Units;

internal sealed class UnitFileWriter : IUnitFileWriter
{
    public void Write(string path, Action<Stream> write)
    {
        var staging = path + "." + Environment.ProcessId.ToString(CultureInfo.InvariantCulture) + ".tmp";
        using (var stream = new FileStream(staging, FileMode.Create, FileAccess.Write, FileShare.None,
                   1 << 16, FileOptions.SequentialScan))
        {
            write(stream);
        }
        File.Move(staging, path, overwrite: true);
    }
}
