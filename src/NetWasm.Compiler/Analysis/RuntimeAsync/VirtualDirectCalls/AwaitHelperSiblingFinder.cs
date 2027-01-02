// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;

internal sealed class AwaitHelperSiblingFinder(ITypeFinder types, IMethodRepository methods) : IAwaitHelperSiblingFinder
{
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public MethodInstanceModel Find(MethodInstanceModel helper, string name)
    {
        ArgumentNullException.ThrowIfNull(helper);
        ArgumentNullException.ThrowIfNull(name);
        var awaited = DefinitionName(helper.Definition.Signature.ParameterSignatureTypes[0]);
        var runtime = _types.FindType(RuntimeAsyncVirtualRequest.RuntimeAsyncName, "an await of a virtual method");
        var method = runtime.Methods.Select(_methods.GetMethod).ContractMember(candidate => candidate.Name == name &&
            candidate.GenericArity == helper.Definition.GenericArity &&
            candidate.Signature.ParameterSignatureTypes.Length > 0 &&
            DefinitionName(candidate.Signature.ParameterSignatureTypes[0]) == awaited,
            RuntimeAsyncVirtualRequest.RuntimeAsyncName, name, $"taking {awaited}");
        return new MethodInstanceModel(method, helper.DeclaringType, helper.MethodArguments,
            method.Signature.Substitute([], helper.MethodArguments));
    }

    private static string? DefinitionName(CliTypeIdentity type) => type.Shape switch
    {
        CliTypeShape.ManagedByReference => DefinitionName(type.ElementType!),
        CliTypeShape.GenericInstantiation => type.ElementType!.FullName,
        _ => type.FullName,
    };
}
