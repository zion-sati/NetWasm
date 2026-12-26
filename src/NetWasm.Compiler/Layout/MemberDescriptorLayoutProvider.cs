// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Layout;

internal sealed class MemberDescriptorLayoutProvider(
    ManagedLayoutSnapshot snapshot) : IMemberDescriptorLayout
{
    private readonly ManagedLayoutSnapshot _snapshot = snapshot ??
        throw new ArgumentNullException(nameof(snapshot));

    public int DeclaringTypeIdOffset =>
        _snapshot.StaticData.MemberDescriptorDeclaringTypeIdOffset;
    public int RequiresDeclaringTypeOffset =>
        _snapshot.StaticData.MemberDescriptorRequiresDeclaringTypeOffset;

    public ProgramNumber GetDescriptorAddress(MethodInstanceModel method) =>
        _snapshot.StaticData.MethodDescriptors.TryGetValue(
            method.CanonicalName,
            out var address)
            ? new(ProgramNumberKind.MethodDescriptor, address)
            : throw Missing("method", method.CanonicalName);

    public ProgramNumber GetDescriptorAddress(FieldInstanceModel field) =>
        _snapshot.StaticData.FieldDescriptors.TryGetValue(field.CanonicalName, out var address)
            ? new(ProgramNumberKind.FieldDescriptor, address)
            : throw Missing("field", field.CanonicalName);

    private static CompilerException Missing(string kind, string identity) => new(
        new CompilerDiagnostic(
            DiagnosticCode.RuntimeContract,
            $"{kind} descriptor '{identity}' was not assigned static storage"));
}
