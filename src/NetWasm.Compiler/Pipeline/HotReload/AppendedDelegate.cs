// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json.Serialization;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>The functions that call the delegates of a type of which the program called none.</summary>
/// <param name="Type">The type's name.</param>
/// <param name="Invoke">Its Invoke method, which has no function of its own.</param>
/// <param name="Function">The index of the function that calls one.</param>
/// <param name="Multicast">The index of the one that calls a delegate made of several.</param>
internal sealed record AppendedDelegate([property: JsonRequired] string Type, [property: JsonRequired] CompiledMethodKey Invoke, int Function, int Multicast);
