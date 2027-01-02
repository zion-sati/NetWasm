// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.LibraryMessages;

// A static method of one string that returns a string either gives its key back or returns the key's text in its library's
// string table. A call that would run its type's class constructor at a precise point, or to a method marked NoInlining,
// is not read.
internal sealed class LookupKindReader(
    ICalleeMethodBodyReader calleeBodies,
    ITypeRepository types,
    IPreciseStaticConstructorClassifier constructors,
    IReturnedArgumentClassifier returnedArguments,
    IResourceTableLookupReader tableLookups) : ILookupKindReader
{
    private readonly ICalleeMethodBodyReader _calleeBodies = calleeBodies ?? throw new ArgumentNullException(nameof(calleeBodies));
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IPreciseStaticConstructorClassifier _constructors = constructors ?? throw new ArgumentNullException(nameof(constructors));
    private readonly IReturnedArgumentClassifier _returnedArguments =
        returnedArguments ?? throw new ArgumentNullException(nameof(returnedArguments));
    private readonly IResourceTableLookupReader _tableLookups = tableLookups ?? throw new ArgumentNullException(nameof(tableLookups));

    private readonly ConcurrentDictionary<EntityKey, LookupKind> _lookups = new();

    public LookupKind Read(MethodInstanceModel lookup)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        var definition = lookup.Definition;
        return !definition.IsStatic || definition.IsVirtual || definition.IsNoInlining || definition.GenericArity != 0 ||
            !lookup.DeclaringType.TypeArguments.IsEmpty ||
            definition.Signature.ParameterSignatureTypes is not [{ CanonicalName: "primitive:string" }] ||
            definition.Signature.ReturnSignatureType.CanonicalName != "primitive:string"
                ? default
                : _lookups.GetOrAdd(definition.Key, _ => Classify(lookup));
    }

    private LookupKind Classify(MethodInstanceModel lookup) =>
        _constructors.Classify(_types.GetTypeDefinition(lookup.Definition.DeclaringType)) ||
        !_calleeBodies.TryReadMethodBody(lookup, out var body) ? default
        : _returnedArguments.Classify(body) ? new(true, null)
        : new(false, _tableLookups.Read(body));
}
