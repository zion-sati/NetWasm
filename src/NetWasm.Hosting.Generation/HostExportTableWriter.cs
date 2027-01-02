// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;
using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>Writes createExports: the functions JavaScript calls, by name.</summary>
public sealed class HostExportTableWriter : IHostTableWriter
{
    private readonly IHostExportWriter _exports;

    public HostExportTableWriter(IHostExportWriter exports) =>
        _exports = exports ?? throw new ArgumentNullException(nameof(exports));

    public HostExpression Write(JavaScriptHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var interop = request.Interop;
        var code = new StringBuilder("(host) {\n    return Object.freeze({\n");
        var helpers = ImmutableArray.CreateBuilder<HostHelper>();
        foreach (var export in interop.Exports)
        {
            var line = _exports.Write(export)
                ?? throw new InvalidOperationException($"A generated host does not serve the export {export.Name}.");
            code.Append(CultureInfo.InvariantCulture, $"      [\"{JsonEncodedText.Encode(export.Name)}\"]: {line.Code},\n");
            helpers.AddRange(line.Helpers);
        }
        return new(code.Append("    });\n  }").ToString(), helpers.ToImmutable());
    }
}
