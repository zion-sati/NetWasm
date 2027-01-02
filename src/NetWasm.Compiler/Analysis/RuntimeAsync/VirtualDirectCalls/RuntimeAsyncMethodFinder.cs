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

internal sealed class RuntimeAsyncMethodFinder(ITypeFinder types, IMethodRepository methods, string name) : IRuntimeAsyncMethodFinder
{
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly string _name = name ?? throw new ArgumentNullException(nameof(name));
    private MethodInstanceModel? _found;

    public MethodInstanceModel Find()
    {
        if (_found is not null) return _found;
        var runtime = _types.FindType(RuntimeAsyncVirtualRequest.RuntimeAsyncName, "an await of a virtual method");
        var method = runtime.Methods.Select(_methods.GetMethod)
            .ContractMember(candidate => candidate.Name == _name, RuntimeAsyncVirtualRequest.RuntimeAsyncName, _name);
        return _found = new MethodInstanceModel(method, CliTypeIdentity.FromDefinition(runtime), [], method.Signature);
    }
}
