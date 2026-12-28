// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// The order is the newobj's own: the arguments are evaluated, the class's initializer runs and the object is allocated at
// the creation, then the constructor runs. The object stays in a local of its own, since the stack at the call can hold
// it only once.
internal sealed class ConstructionExpander(IObjectCreationMethodResolver creations) : IConstructionExpander
{
    private readonly IObjectCreationMethodResolver _creations = creations ?? throw new ArgumentNullException(nameof(creations));

    public ExpandedConstruction Expand(CilInstruction construction, MethodInstanceModel constructor, int firstLocal)
    {
        ArgumentNullException.ThrowIfNull(construction);
        ArgumentNullException.ThrowIfNull(constructor);
        var parameters = constructor.Signature.ParameterSignatureTypes;
        var arguments = Enumerable.Range(firstLocal, parameters.Length).ToArray();
        var made = firstLocal + parameters.Length;
        List<CilInstruction> code =
        [
            .. arguments.Reverse().Select(static local => Local(CilOperation.StoreLocal, local)),
            construction with { Operand = new CilOperand.MethodInstance(_creations.Resolve(constructor.DeclaringType)) },
            Local(CilOperation.StoreLocal, made),
            Local(CilOperation.LoadLocal, made),
            .. arguments.Select(static local => Local(CilOperation.LoadLocal, local)),
            construction with { Operation = CilOperation.Call, Operand = new CilOperand.MethodInstance(constructor) },
            Local(CilOperation.LoadLocal, made),
        ];
        return new(code, code.Count - 2, [.. parameters, constructor.DeclaringType]);
    }

    private static CilInstruction Local(CilOperation operation, int local) => new(0, 1, operation, new CilOperand.Index(local));
}
