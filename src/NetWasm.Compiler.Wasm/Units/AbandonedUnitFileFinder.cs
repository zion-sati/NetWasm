// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Finds them by the process that <see cref="UnitFileWriter"/> puts in the name of a file it has not finished.</summary>
internal sealed class AbandonedUnitFileFinder : IAbandonedUnitFileFinder
{
    public IReadOnlyCollection<string> Find(string directory) =>
        [.. Directory.EnumerateFiles(directory, "*" + UnitFileWriter.Unfinished).Where(static path =>
            Path.GetExtension(Path.GetFileNameWithoutExtension(path)) is [_, .. var number] &&
            int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var writer) &&
            !Runs(writer))];

    private static bool Runs(int id)
    {
        try
        {
            using var process = Process.GetProcessById(id);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
