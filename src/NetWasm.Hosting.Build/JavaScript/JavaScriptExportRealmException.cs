// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>An export uses a value its host realm cannot pass.</summary>
internal sealed class JavaScriptExportRealmException(string message) : ArgumentException(message);
