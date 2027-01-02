// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>An assembly that was parsed for a compile, with all it was parsed with beside its bytes.</summary>
internal sealed record HeldAssembly(
    ManagedAssembly Assembly,
    AssignedDefinitions Definitions,
    ImmutableDictionary<string, string> Aliases,
    ImmutableDictionary<(AssemblyIdentity Assembly, string FullName), AssemblyIdentity>? TypeForwarders,
    IReadOnlyCollection<AnsweredVariadicCall> VariadicCalls);
