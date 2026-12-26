// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>
/// Adds the function <see cref="CommandHostSourceWriter"/>'s entry calls. JavaScript declares a module's functions before
/// it runs the module's code, so the function can follow the bundle.
/// </summary>
internal sealed class CommandHostModuleWriter : ICommandHostModuleWriter
{
    private readonly IHostFileListWriter _files;

    public CommandHostModuleWriter(IHostFileListWriter files) => _files = files ?? throw new ArgumentNullException(nameof(files));

    public string Write(string bundle, IReadOnlyList<PageHostFile> files)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(files);
        return new StringBuilder(bundle)
            .AppendLine().AppendLine($"function {CommandHostSourceWriter.FilesFunction}() {{")
            .Append(_files.Write("files", files))
            .AppendLine("return files;")
            .AppendLine("}").ToString();
    }
}
