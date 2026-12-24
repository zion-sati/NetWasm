// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Text;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>
/// Adds the function <see cref="CustomHostSourceWriter"/>'s entry calls. JavaScript declares a module's functions before
/// it runs the module's code, so the function can follow the bundle.
/// </summary>
internal sealed class CustomHostModuleWriter : ICustomHostModuleWriter
{
    public string Write(string bundle, IReadOnlyList<WorkerJavaScriptExport> exports, IReadOnlyList<PageHostFile> files)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(exports);
        ArgumentNullException.ThrowIfNull(files);
        var source = new StringBuilder(bundle);
        source.AppendLine().AppendLine($"function {CustomHostSourceWriter.BuildFunction}() {{");
        source.AppendLine("  return {");
        source.Append("    exports: Object.freeze([")
            .AppendJoin(", ", exports.Select(export => BrowserHostSource.Json(export.Name))).AppendLine("]),");
        source.AppendLine("    files: Object.freeze([");
        foreach (var file in files)
        {
            source.Append("      Object.freeze({ name: ").Append(BrowserHostSource.Json(file.Name))
                .Append(", kind: ").Append(BrowserHostSource.Json(file.Kind))
                .Append(", size: ").Append(file.Size.ToString(CultureInfo.InvariantCulture))
                .Append(", sha256: ").Append(BrowserHostSource.Json(file.Sha256)).AppendLine(" }),");
        }
        source.AppendLine("    ]),");
        source.AppendLine("  };");
        source.AppendLine("}");
        return source.ToString();
    }
}
