// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.FastEdits.Compilation;

internal sealed class Win32ResourceFactory : IWin32ResourceFactory
{
    public Stream Create(GeneratedProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var (arguments, folder) = (project.Project.Arguments, project.Project.Folder);
        if (arguments.Win32ResourceFile is { } resources) return File.OpenRead(Path.GetFullPath(resources, folder));
        using var manifest = arguments.Win32Manifest is { } manifestFile ? File.OpenRead(Path.GetFullPath(manifestFile, folder)) : null;
        using var icon = arguments.Win32Icon is { } iconFile ? File.OpenRead(Path.GetFullPath(iconFile, folder)) : null;
        return project.Compilation.CreateDefaultWin32Resources(versionResource: true, arguments.NoWin32Manifest, manifest, icon);
    }
}
