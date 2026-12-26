// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace NetWasm.Compiler.Browser.Hosts;

internal sealed class BrowserHostEntryWriter : IBrowserHostEntryWriter
{
    public string Write(BrowserHostEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var source = new StringBuilder();
        source.Append("import { createCustomHost } from ").Append(Quote($"{entry.HelperFolder}/host-custom.mjs")).Append(";\n");
        if (entry.MountsFiles)
        {
            source.Append("import { createBrowserFileMounts } from ").Append(Quote($"{entry.HelperFolder}/browser-file-mounts.mjs")).Append(";\n");
            source.Append("const fileMounts = createBrowserFileMounts(Object.freeze({ readBlobSync: null, openInPlace: null }));\n");
            // The program before this imports a helper called sync.
            source.Append("const { mount: mountFiles, unmount: unmountFiles, sync: syncFiles } = fileMounts;\n");
            source.Append("export { mountFiles as mount, unmountFiles as unmount, syncFiles as sync };\n");
        }
        source.Append("export const createHost = createCustomHost({\n");
        source.Append("  arguments: Object.freeze([]),\n  environment: Object.freeze([]),\n");
        source.Append("  exports: Object.freeze([").AppendJoin(", ", entry.Exports.Select(Quote)).Append("]),\n");
        source.Append("  files: Object.freeze([]),\n");
        if (entry.MountsFiles) source.Append("  hostFiles: fileMounts.hostFiles,\n");
        source.Append("  modules: Object.freeze({}),\n  program,\n});\n");
        return source.ToString();
    }

    private static string Quote(string text) => $"\"{JsonEncodedText.Encode(text)}\"";
}
