// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json.Serialization;

namespace NetWasm.Compiler.LoadedCompilers;

[JsonSerializable(typeof(LoadedCompilerNote))]
[JsonSerializable(typeof(RunningProcess))]
[JsonSerializable(typeof(LoadedCompilerRequest))]
[JsonSerializable(typeof(LoadedCompilerAnswer))]
[JsonSerializable(typeof(NameDigests))]
internal sealed partial class LoadedCompilerJsonContext : JsonSerializerContext;
