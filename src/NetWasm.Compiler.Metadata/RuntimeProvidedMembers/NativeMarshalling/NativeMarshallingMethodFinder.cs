// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

internal sealed class NativeMarshallingMethodFinder(
    ITypeFinderFactory types,
    MetadataCompilationSnapshot snapshot,
    IMethodRepository methods) : INativeMarshallingMethodFinder
{
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ITypeFinderFactory _finders = types ?? throw new ArgumentNullException(nameof(types));
    private readonly MetadataCompilationSnapshot _snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
    private ITypeFinder? _types;

    private ITypeFinder Types => _types ??= _finders.Create(_snapshot);

    public MethodInstanceModel Find(string typeName, string name, int? genericArity = null, int? parameterCount = null)
    {
        var type = Types.FindType(typeName, NativeMarshallingMembers.Feature);
        var method = type.Methods.Select(_methods.GetMethod)
            .ContractMember(method => method.Name == name && (genericArity is null || method.GenericArity == genericArity) &&
                (parameterCount is null || method.Signature.ParameterTypes.Length == parameterCount), typeName, name);
        return new(method, CliTypeIdentity.FromDefinition(type), [], method.Signature);
    }
}
