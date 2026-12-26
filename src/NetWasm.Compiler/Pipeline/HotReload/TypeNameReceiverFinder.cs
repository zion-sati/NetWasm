// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class TypeNameReceiverFinder(ITypeFinderFactory types, IMethodRepositoryFactory methods) : ITypeNameReceiverFinder
{
    private const string TypeName = "System.Runtime.InteropServices.ProgramSidecars", MethodName = "AddTypeSymbols";

    private readonly ITypeFinderFactory _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepositoryFactory _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public EntityKey Find(MetadataCompilationSnapshot metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        var definitions = _methods.Create(metadata);
        return _types.Create(metadata).FindType(TypeName, "hot reload").Methods.Select(definitions.GetMethod)
            .ContractMember(static method => method.Name == MethodName, TypeName, MethodName).Key;
    }
}
