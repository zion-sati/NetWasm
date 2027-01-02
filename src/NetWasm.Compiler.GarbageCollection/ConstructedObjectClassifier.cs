// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection;

public sealed class ConstructedObjectClassifier(
    ITypeRepository types,
    IMethodRepository methods) : IConstructedObjectClassifier
{
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public bool Classify(CilInstruction construction)
    {
        ArgumentNullException.ThrowIfNull(construction);
        var type = construction.Operand is CilOperand.MethodInstance constructor
            ? constructor.Value.DeclaringType
            : CliTypeIdentity.FromDefinition(_types.GetTypeDefinition(
                _methods.GetMethod(((CilOperand.Entity)construction.Operand).Key).DeclaringType));
        return type.StackKind == CliValueKind.ManagedReference;
    }
}
