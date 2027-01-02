// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json.Serialization;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// The static constructor of a type an edit added: its function, the function that runs it once, and where the word is that says
/// whether it ran.
/// </summary>
internal sealed record AppendedInitializer(CompiledMethodKey Constructor, int ConstructorFunction, int Function, int Guard)
{
    // What the program finds the guard by.
    [JsonIgnore]
    public string GuardKey => Constructor.Constructed ?? StaticInitializerGuard.KeyFor(Constructor.Definition);
}
