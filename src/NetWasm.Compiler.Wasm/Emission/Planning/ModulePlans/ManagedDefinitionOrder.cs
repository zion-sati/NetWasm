// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

// The managed functions the module defines, in the order of their indices: the definitions, then the constructed methods.
internal sealed record ManagedDefinitionOrder(
    ImmutableArray<ManagedDefinitionEmission> Methods,
    ImmutableArray<ManagedMethodIdentity> ConstructedMethods);
