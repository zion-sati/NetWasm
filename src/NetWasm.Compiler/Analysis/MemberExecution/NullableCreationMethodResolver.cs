// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.MemberExecution;

// Nullable<T>'s implicit conversion from T, which does what its constructor does and returns the nullable.
internal sealed class NullableCreationMethodResolver(
    ITypeDefinitionResolver typeDefinitions,
    IMethodRepository methods,
    IMethodInstanceResolver instances,
    ISymbolFormatter symbols) : INullableCreationMethodResolver
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _instances = instances ?? throw new ArgumentNullException(nameof(instances));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public MethodInstanceModel Resolve(CliTypeIdentity nullable)
    {
        ArgumentNullException.ThrowIfNull(nullable);
        var conversion = _typeDefinitions.ResolveTypeIdentity(nullable).Methods
            .Select(_methods.GetMethod)
            .Single(static method => method is { Name: "op_Implicit", IsStatic: true });
        return _instances.ResolveMethodInstance(
            conversion.Key.Assembly,
            conversion.Key.MetadataToken,
            _symbols.Format(conversion),
            0,
            new CliGenericContext(nullable.TypeArguments, [])) with
        {
            DeclaringType = nullable,
        };
    }
}
