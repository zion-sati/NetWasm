// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Constants;

// One query of the core library (IProgramFactQueries): a static method of the type, looked up once a method of its name is
// called.
internal sealed class ProgramQueryCallClassifier(
    ITypeFinder types,
    IMethodRepository methods,
    string declaringType,
    string name,
    string feature) : IProgramQueryCallClassifier
{
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly string _declaringType = declaringType ?? throw new ArgumentNullException(nameof(declaringType));
    private readonly string _name = name ?? throw new ArgumentNullException(nameof(name));
    private readonly string _feature = feature ?? throw new ArgumentNullException(nameof(feature));
    private EntityKey? _query;

    public bool Calls(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return instruction is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value.Definition: { IsStatic: true } method } } &&
            method.Name == _name && method.Key == Query();
    }

    private EntityKey Query() => _query ??= _types.FindType(_declaringType, _feature).Methods.Select(_methods.GetMethod)
        .ContractMember(method => method.Name == _name && method.IsStatic, _declaringType, _name, "as a static method").Key;
}
