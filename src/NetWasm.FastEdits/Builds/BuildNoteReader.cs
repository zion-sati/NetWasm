// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace NetWasm.FastEdits.Builds;

/// <summary>Reads what an earlier step of a build noted. The user sees why that fails, so it names the file.</summary>
internal static class BuildNoteReader
{
    public static T Read<T>(string path, JsonTypeInfo<T> type)
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllBytes(path), type) ?? throw new JsonException("It has no value.");
        }
        catch (JsonException failure)
        {
            throw new JsonException($"{path} is damaged: {failure.Message}", failure);
        }
    }
}
