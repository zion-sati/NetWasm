// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ValueSets.Audit;

internal sealed class AuditMethodFinder(ITypeFinder types, IMethodRepository methods, string name) : IAuditMethodFinder
{
    private const string TypeName = "System.Runtime.CompilerServices.ValueSetAudit";

    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly string _name = name ?? throw new ArgumentNullException(nameof(name));
    private MethodInstanceModel? _found;

    public MethodInstanceModel Find()
    {
        if (_found is not null) return _found;
        var type = _types.FindType(TypeName, "the value set audit");
        var method = type.Methods.Select(_methods.GetMethod).ContractMember(method => method.Name == _name, TypeName, _name);
        return _found = new(method, CliTypeIdentity.FromDefinition(type), [], method.Signature);
    }
}
