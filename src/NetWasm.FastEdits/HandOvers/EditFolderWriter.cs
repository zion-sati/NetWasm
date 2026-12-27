// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Security.Cryptography;
using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.HandOvers;

/// <summary>Gives each edit a folder. Nobody can guess its name, so none is there before.</summary>
internal sealed class EditFolderWriter(IAssemblyFolderWriter folders) : IEditFolderWriter
{
    private readonly IAssemblyFolderWriter _folders = folders ?? throw new ArgumentNullException(nameof(folders));

    public string Write(EditBuild build, EmittedAssembly assembly)
    {
        ArgumentNullException.ThrowIfNull(build);
        ArgumentNullException.ThrowIfNull(assembly);
        // Without its own folder the project was cleaned, and the build that comes makes it.
        if (!Directory.Exists(build.Folder)) throw new BuildNeededException("The folder of the edits is gone.");
        var name = RandomNumberGenerator.GetHexString(EditFolderName.Length, lowercase: true);
        _folders.Write(Path.Combine(build.Folder, name), build.AssemblyName, assembly);
        return name;
    }
}
