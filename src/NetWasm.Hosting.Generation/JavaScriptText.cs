// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;

namespace NetWasm.Hosting.Generation;

internal static class JavaScriptText
{
    /// <summary>The JavaScript string literal of a text.</summary>
    public static string Quote(string text) => "\"" + JsonEncodedText.Encode(text) + "\"";
}
