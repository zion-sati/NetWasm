// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.Hosting.Build.HotReload;

namespace NetWasm.FastEdits.Placing;

internal sealed class EditPlacer(IChangedFileWriter files) : IEditPlacer
{
    private readonly IChangedFileWriter _files = files ?? throw new ArgumentNullException(nameof(files));

    public void Place(EditPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        foreach (var file in placement.Moved) File.Move(file.From, file.To, overwrite: true);
        foreach (var file in placement.Written)
        {
            if (file.Content is { } content) _files.Write(file.Path, content);
            else File.Delete(file.Path);
        }
    }
}
