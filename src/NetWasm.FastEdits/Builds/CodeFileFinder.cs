// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NetWasm.FastEdits.Builds;

internal sealed class CodeFileFinder : ICodeFileFinder
{
    public IEnumerable<string> Find(IEnumerable<string> assemblies, string compilerFolder, string buildFolder)
    {
        ArgumentNullException.ThrowIfNull(assemblies);
        ArgumentException.ThrowIfNullOrEmpty(compilerFolder);
        ArgumentException.ThrowIfNullOrEmpty(buildFolder);
        // No argument names the libraries that an analyzer or a task brings. They are beside it, or come from the C# compiler or MSBuild.
        return assemblies.Select(static file => Path.GetDirectoryName(Path.GetFullPath(file))!).Append(Path.GetFullPath(compilerFolder)).Append(Path.GetFullPath(buildFolder)).Distinct()
            .SelectMany(static folder => Directory.GetFiles(folder, "*.dll"));
    }
}
