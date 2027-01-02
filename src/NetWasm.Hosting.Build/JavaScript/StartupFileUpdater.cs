// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.Json;

namespace NetWasm.Hosting.Build.JavaScript;

internal sealed class StartupFileUpdater(IHostFileJsonWriter writer) : IStartupFileUpdater
{
    private readonly IHostFileJsonWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));

    public string Update(string files, ImmutableDictionary<string, string> digests)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(digests);
        using var last = JsonDocument.Parse(files);
        return _writer.Write(last.RootElement.EnumerateArray().Select(file =>
        {
            var kind = Text(file, "kind");
            // The list has no sizes.
            return new PageHostFile(Text(file, "name"), kind, digests.GetValueOrDefault(kind) ?? Text(file, "sha256"), 0);
        }));
    }

    private static string Text(JsonElement file, string name) => file.GetProperty(name).GetString()!;
}
