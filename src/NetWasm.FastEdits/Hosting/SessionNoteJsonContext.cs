// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json.Serialization;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.Builds;
using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Hosting;

[JsonSerializable(typeof(SessionNote))]
[JsonSerializable(typeof(RunningProcess))]
[JsonSerializable(typeof(CSharpNote))]
[JsonSerializable(typeof(InputsNote))]
[JsonSerializable(typeof(SiteMap))]
internal sealed partial class SessionNoteJsonContext : JsonSerializerContext;
