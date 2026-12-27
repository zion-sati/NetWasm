// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;
using System.Text.Json;

namespace NetWasm.Hosting.Build.HotReload;

internal sealed class HotReloadRecordUpdater : IHotReloadRecordUpdater
{
    public string? Update(string record, string moduleSitePath, HotReloadProgram program)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(program);
        using var last = JsonDocument.Parse(record);
        if (!last.RootElement.GetProperty("programs").TryGetProperty(program.Build.Program, out _)) return null;
        using var content = new MemoryStream();
        using (var json = new Utf8JsonWriter(content, new() { Indented = true, NewLine = "\n" }))
        {
            json.WriteStartObject();
            json.WriteString("site", last.RootElement.GetProperty("site").GetString());
            json.WriteStartObject("programs");
            foreach (var one in last.RootElement.GetProperty("programs").EnumerateObject())
            {
                if (one.NameEquals(program.Build.Program)) HotReloadProgramWriter.Write(json, moduleSitePath, program);
                else one.WriteTo(json);
            }
            json.WriteEndObject();
            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(content.ToArray());
    }
}
