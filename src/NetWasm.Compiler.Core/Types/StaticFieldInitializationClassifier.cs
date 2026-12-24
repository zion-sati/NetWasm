// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Core.Types;

public sealed class StaticFieldInitializationClassifier(
    ITypeRepository types,
    IStaticFieldAccessClassifier accesses,
    IStaticFieldOwnerReader owners,
    IEntryStaticAccessReader entries) : IStaticFieldInitializationClassifier
{
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IStaticFieldAccessClassifier _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));
    private readonly IStaticFieldOwnerReader _owners = owners ?? throw new ArgumentNullException(nameof(owners));
    private readonly IEntryStaticAccessReader _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public bool IsInitializedFor(
        MethodDefinitionModel accessor,
        CliTypeIdentity? accessorDeclaringType,
        ImmutableArray<CilInstruction> body,
        ArrayBoundsProof? proof,
        CilInstruction access)
    {
        ArgumentNullException.ThrowIfNull(accessor);
        ArgumentNullException.ThrowIfNull(access);
        if (!_accesses.Classify(access))
            return false;
        var owner = _owners.Read(access);
        return IsOwnInstanceMethod(accessor, accessorDeclaringType, owner) ||
            proof is not null && proof.Instructions == body && proof.Contains(access) &&
            proof.ProvesInitialized(access.Offset) ||
            // An access at the body's entry runs before everything else in it,
            // and when its check fails the method leaves before any other access.
            // Only the entry accesses before this one have run, so of two entry
            // accesses to one type, the first keeps its check.
            _entries.Read(body).TakeWhile(entry => entry.Offset != access.Offset)
                .Any(entry => _owners.Read(entry).Initializes(owner));
    }

    // ECMA-335 I.8.9.5: a precise type initializes before any of its
    // constructors runs, and an instance of a reference type exists only after
    // one of them ran. So an instance method of such a type finds its own type
    // initialized, or initializing on this thread. A value type's instance
    // methods run on default instances that no constructor made, and a
    // BeforeFieldInit type initializes on field access only, so both keep
    // their checks.
    private bool IsOwnInstanceMethod(
        MethodDefinitionModel accessor,
        CliTypeIdentity? accessorDeclaringType,
        StaticFieldOwner owner)
    {
        if (accessor.IsStatic || accessor.DeclaringType != owner.Type)
            return false;
        var definition = _types.GetTypeDefinition(owner.Type);
        return !definition.IsBeforeFieldInit && !definition.IsValueType &&
            new StaticFieldOwner(accessor.DeclaringType, accessorDeclaringType).Initializes(owner);
    }
}
