// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// What eng/build-single-trigonometry-digests.mjs wrote of the C library in the pinned Emscripten.
internal static class SingleTrigonometryDigests
{
    public static JsonElement Read()
    {
        var path = Path.Combine(TestAssets.FindRepositoryRoot(), "tests", "NetWasm.Compiler.Tests", "Analysis", "Constants",
            "single-trigonometry-digests.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.Clone();
    }
}
