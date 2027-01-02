// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json.Serialization;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Warnings;

/// <summary>A warning of code the program reaches: the method whose code or declaration it is about, by its definition's name, and what the build says of it.</summary>
internal sealed record ProgramWarning(DiagnosticCode Code, string Method, string Text)
{
    [JsonIgnore]
    public string Id => $"NW{(int)Code}";
}
