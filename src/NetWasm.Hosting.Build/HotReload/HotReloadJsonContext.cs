// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace NetWasm.Hosting.Build.HotReload;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(HotReloadBuild))]
[JsonSerializable(typeof(DevelopmentServerState))]
[ExcludeFromCodeCoverage]
internal sealed partial class HotReloadJsonContext : JsonSerializerContext;
