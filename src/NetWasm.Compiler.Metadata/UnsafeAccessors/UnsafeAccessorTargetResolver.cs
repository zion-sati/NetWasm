// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors;

internal sealed class UnsafeAccessorTargetResolver : IUnsafeAccessorTargetResolver
{
    private readonly IUnsafeAccessorSignatureReader _signatures;
    private readonly ITypeDefinitionResolver _definitions;
    private readonly ImmutableDictionary<UnsafeAccessorMemberKind, IUnsafeAccessorMemberResolver> _members;
    private readonly IUnsafeAccessorOwnerReader _owners;
    private readonly IUnsafeAccessorSignatureTranslator _translator;
    private readonly IUnsafeAccessorArrayBinder _arrays;
    private readonly IUnsafeAccessorTranslationChecker _checker;
    private readonly IUnsafeAccessorMemberBinder _binder;
    private readonly IUnsafeAccessorFailureBuilder _failures;

    public UnsafeAccessorTargetResolver(
        IUnsafeAccessorSignatureReader signatures,
        ITypeDefinitionResolver definitions,
        ImmutableDictionary<UnsafeAccessorMemberKind, IUnsafeAccessorMemberResolver> members,
        IUnsafeAccessorOwnerReader owners,
        IUnsafeAccessorSignatureTranslator translator,
        IUnsafeAccessorArrayBinder arrays,
        IUnsafeAccessorTranslationChecker checker,
        IUnsafeAccessorMemberBinder binder,
        IUnsafeAccessorFailureBuilder failures)
    {
        _signatures = signatures ?? throw new ArgumentNullException(nameof(signatures));
        _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
        _members = members ?? throw new ArgumentNullException(nameof(members));
        _owners = owners ?? throw new ArgumentNullException(nameof(owners));
        _translator = translator ?? throw new ArgumentNullException(nameof(translator));
        _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));
        _checker = checker ?? throw new ArgumentNullException(nameof(checker));
        _binder = binder ?? throw new ArgumentNullException(nameof(binder));
        _failures = failures ?? throw new ArgumentNullException(nameof(failures));
        if (members.Count != Enum.GetValues<UnsafeAccessorMemberKind>().Length ||
            Enum.GetValues<UnsafeAccessorMemberKind>().Any(kind => !members.ContainsKey(kind)))
            throw new ArgumentException("Every accessor kind requires exactly one member resolver.", nameof(members));
    }

    public UnsafeAccessorBinding Resolve(MethodInstanceModel accessor)
    {
        ArgumentNullException.ThrowIfNull(accessor);
        var declaration = accessor.Definition.UnsafeAccessor ??
            throw new ArgumentException("The method is not an unsafe accessor declaration.", nameof(accessor));
        if (declaration.IsMalformed || !accessor.Definition.IsStatic ||
            !_members.TryGetValue((UnsafeAccessorMemberKind)declaration.Kind, out var members))
            return _failures.Build(UnsafeAccessorFailure.BadImageFormat);

        var kind = (UnsafeAccessorMemberKind)declaration.Kind;
        var signature = _signatures.Read(accessor.Definition);
        var translations = declaration.TypeTranslations;
        if (translations is not null)
        {
            if (_translator.Translate(signature, translations, UnsafeAccessorTypeNameScope.Of(accessor), out var translated) is { } invalid)
                return _failures.Build(invalid);
            signature = translated;
        }
        var owned = _owners.Read(kind, declaration, signature, accessor.DeclaringType.TypeArguments.Length);
        if (owned.Failure is { } unowned) return _failures.Build(unowned);
        var (receiver, owner) = (owned.Receiver, owned.Owner);
        if (owner.Shape is CliTypeShape.Array or CliTypeShape.SzArray)
            return _arrays.Bind(kind, owner, signature, accessor);

        var ownerDefinition = _definitions.ResolveTypeIdentity(owner);
        if (kind is UnsafeAccessorMemberKind.Method or UnsafeAccessorMemberKind.Field &&
            ownerDefinition.IsValueType && receiver.Shape != CliTypeShape.ManagedByReference)
            return _failures.Build(UnsafeAccessorFailure.BadImageFormat);

        var name = kind == UnsafeAccessorMemberKind.Constructor ? ".ctor"
            : declaration.NameSpecified ? declaration.Name ?? "" : accessor.Definition.Name;
        return Bind(members.Resolve(new(kind, name, accessor.Definition, signature, ownerDefinition))) with
        {
            Asked = new(kind is UnsafeAccessorMemberKind.Field or UnsafeAccessorMemberKind.StaticField ? MemberLookupKind.Field : MemberLookupKind.Method, name),
        };

        UnsafeAccessorBinding Bind(UnsafeAccessorMemberMatch match)
        {
            if (match is UnsafeAccessorMemberMatch.Failure failure)
                return _failures.Build(failure.Kind);
            if (translations is not null && _checker.Check(kind, signature, translations, accessor) is { } issue)
                return _failures.Build(issue.Failure) with { Undefined = issue.Undefined };
            return _binder.Bind(match, kind, owner, accessor);
        }
    }
}
