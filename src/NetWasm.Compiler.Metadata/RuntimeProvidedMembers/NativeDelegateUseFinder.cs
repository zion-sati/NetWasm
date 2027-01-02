// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

// Marshal's conversions, and a P/Invoke or a call through a function pointer that takes or returns a delegate, are the ways to make
// a delegate over a native function or a native pointer to a delegate, and so are Marshal's structure members in a program whose
// structures hold delegates; the core library has no use of its own. A delegate type whose own signature has a delegate in it
// converts that one too once the program makes either.
internal sealed class NativeDelegateUseFinder : INativeDelegateUseFinder
{
    private const string ToDelegate = "GetDelegateForFunctionPointer";
    private const string ToPointer = "GetFunctionPointerForDelegate";

    private readonly INativeDelegateHolderFinder _delegates;
    private readonly INativeDelegateFieldFinder _fields;

    public NativeDelegateUseFinder(INativeDelegateHolderFinder delegates, INativeDelegateFieldFinder fields)
    {
        _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));
        _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    }

    public bool Finds(MetadataCompilationSnapshot snapshot, string conversion)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(conversion);
        return Makes(snapshot, conversion) ||
            Makes(snapshot, conversion == ToDelegate ? ToPointer : ToDelegate) &&
            Stubs(snapshot, ofDelegateTypes: true).Any(signature =>
                signature.ParameterSignatureTypes.Skip(1).Append(signature.ReturnSignatureType).Any(type => IsDelegate(type, orByReference: true)));
    }

    private bool Makes(MetadataCompilationSnapshot snapshot, string conversion) =>
        Refers(snapshot, conversion) ||
        Refers(snapshot, conversion == ToDelegate ? "PtrToStructure" : "StructureToPtr") && _fields.Finds(snapshot) ||
        Stubs(snapshot, ofDelegateTypes: false).Any(signature => conversion == ToPointer
            ? signature.ParameterSignatureTypes.Any(type => IsDelegate(type, orByReference: true))
            : IsDelegate(signature.ReturnSignatureType, orByReference: false) ||
                signature.ParameterSignatureTypes.Any(type => ComesBack(type.Unmodified()) && IsDelegate(type, orByReference: true)));

    // The managed signatures of the native calls that marshal: a delegate type's own stub, or an import's or a calli's.
    private static IEnumerable<MethodSignatureModel> Stubs(MetadataCompilationSnapshot snapshot, bool ofDelegateTypes) => snapshot.Methods
        .Where(method => method.Key.Assembly.Name != CoreLibrary.Name && method.NativeMarshallingStub is { } stub &&
            stub.FunctionPointer is { HeldByFirstArgument: true } == ofDelegateTypes)
        .Select(static method => method.Signature);

    private bool IsDelegate(CliTypeIdentity type, bool orByReference)
    {
        type = type.Unmodified();
        return _delegates.Finds(orByReference && type.Shape == CliTypeShape.ManagedByReference ? type.ElementType! : type);
    }

    private static bool ComesBack(CliTypeIdentity type) => type.Shape is CliTypeShape.ManagedByReference or CliTypeShape.SzArray;

    private static bool Refers(MetadataCompilationSnapshot snapshot, string name) => snapshot.Assemblies.Any(assembly =>
        assembly.Identity.Name != CoreLibrary.Name && Refers(assembly.Reader, name));

    private static bool Refers(MetadataReader reader, string name) => reader.MemberReferences.Select(reader.GetMemberReference).Any(member =>
        reader.StringComparer.Equals(member.Name, name) &&
        member.Parent.Kind == HandleKind.TypeReference &&
        reader.StringComparer.Equals(reader.GetTypeReference((TypeReferenceHandle)member.Parent).Name, "Marshal"));
}
