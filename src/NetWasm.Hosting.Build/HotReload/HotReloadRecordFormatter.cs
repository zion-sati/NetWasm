// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;
using System.Text.Json;

namespace NetWasm.Hosting.Build.HotReload;

internal sealed class HotReloadRecordFormatter : IHotReloadRecordFormatter
{
    public string Format(string siteDigest, string moduleSitePath, IReadOnlyList<HotReloadProgram> programs)
    {
        ArgumentNullException.ThrowIfNull(programs);
        using var content = new MemoryStream();
        using (var json = new Utf8JsonWriter(content, new() { Indented = true, NewLine = "\n" }))
        {
            json.WriteStartObject();
            json.WriteString("site", siteDigest);
            json.WriteStartObject("programs");
            foreach (var program in programs) HotReloadProgramWriter.Write(json, moduleSitePath, program);
            json.WriteEndObject();
            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(content.ToArray());
    }
}
