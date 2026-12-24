// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

internal sealed class DelegateInvokeFinder(
    ITypeRepository types,
    IMethodRepository methods,
    ITypeClassifier typeClassifier) : IDelegateInvokeFinder
{
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ITypeClassifier _typeClassifier = typeClassifier ?? throw new ArgumentNullException(nameof(typeClassifier));

    public ImmutableArray<MethodInstanceModel> Find(WasmEmissionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return
        [
            .. request.Methods.Values
                .Concat(request.ConstructedMethods.Values)
                .SelectMany(static method => method.Header.Instructions)
                .Where(static instruction => instruction.Operation is CilOperation.CallVirtual or CilOperation.Call or
                    CilOperation.LoadFunction or CilOperation.LoadVirtualFunction)
                .Select(MethodInstance)
                .Where(method => method.Definition.Name == "Invoke" && _typeClassifier.IsDelegateType(method.Definition.DeclaringType))
                .Concat(request.HostCallbacks.Select(static callback => callback.Invoke))
                .Concat(request.MemberExecution.DelegateInvocation?.Methods.Values ?? [])
                .DistinctBy(static method => method.DeclaringType.CanonicalName)
                .OrderBy(static method => method.DeclaringType.CanonicalName, StringComparer.Ordinal),
        ];
    }

    // An instruction names its method by instance or by definition.
    private MethodInstanceModel MethodInstance(CilInstruction instruction)
    {
        if (instruction.Operand is CilOperand.MethodInstance method)
        {
            return method.Value;
        }
        var definition = _methods.GetMethod(((CilOperand.Entity)instruction.Operand).Key);
        var type = _types.GetTypeDefinition(definition.DeclaringType);
        return new(definition,
            CliTypeIdentity.Named(definition.DeclaringType.Assembly, type.Namespace, type.Name, type.IsValueType),
            [], definition.Signature);
    }
}
