// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json.Serialization;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

[JsonSerializable(typeof(LoadedCompilerStart))]
[JsonSerializable(typeof(DevelopmentServerState))]
[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
internal sealed partial class LoadedCompilerStartJsonContext : JsonSerializerContext;
