// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ConstrainedCalls;

internal sealed class ConstrainedInstanceBinder(IConstrainedInstanceBuilder instances) : IConstrainedInstanceBinder
{
    private readonly IConstrainedInstanceBuilder _instances = instances ?? throw new ArgumentNullException(nameof(instances));

    public MethodInstanceModel Bind(ConstrainedCallSite site)
    {
        var typeArguments = site.Implementation.Key == site.Declaration.Key &&
            site.Call.Operand is CilOperand.MethodInstance declarationCall &&
            declarationCall.Value.DeclaringType.Shape == CliTypeShape.GenericInstantiation
                ? declarationCall.Value.DeclaringType.TypeArguments
                : site.TypeArguments;
        return _instances.Build(site.Implementation, typeArguments, site.MethodArguments);
    }
}
