// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;

namespace NetWasm.Compiler.Wasm.Emission.Methods.Batches;

/// <summary>A method to emit: a definition, or a constructed method when it has an instance.</summary>
/// <param name="Identity">The method.</param>
/// <param name="RecordIdentity">The identity the method's emission record is kept under.</param>
/// <param name="Method">The method's structured body.</param>
/// <param name="Roots">The method's root map.</param>
/// <param name="Definition">The method's definition.</param>
/// <param name="Instance">The constructed method; null for a definition.</param>
internal sealed record ManagedBodySource(
    ManagedMethodIdentity Identity,
    string RecordIdentity,
    StructuredMethod Method,
    MethodRootMap Roots,
    EntityKey Definition,
    MethodInstanceModel? Instance);
