// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MethodLookups;

// The member a class declares that a lookup answers: a method, a field, or a property by its first accessor, with the
// property's type and index parameter types.
internal sealed record LookupMember(
    CliTypeIdentity Type,
    MethodInstanceModel? Method,
    FieldInstanceModel? Field,
    bool OwnTypeOnly,
    CliTypeIdentity MemberType,
    ImmutableArray<CliTypeIdentity> Index)
{
    public static LookupMember Of(CliTypeIdentity type, MethodInstanceModel method, bool ownTypeOnly) =>
        new(type, method, null, ownTypeOnly, method.Signature.ReturnSignatureType, []);

    public static LookupMember Of(CliTypeIdentity type, MethodInstanceModel accessor, bool ownTypeOnly,
        CliTypeIdentity propertyType, ImmutableArray<CliTypeIdentity> index) =>
        new(type, accessor, null, ownTypeOnly, propertyType, index) { IsProperty = true };

    public static LookupMember Of(CliTypeIdentity type, FieldInstanceModel field, bool ownTypeOnly) =>
        new(type, null, field, ownTypeOnly, field.FieldType, []);

    public bool IsProperty { get; init; }
}
