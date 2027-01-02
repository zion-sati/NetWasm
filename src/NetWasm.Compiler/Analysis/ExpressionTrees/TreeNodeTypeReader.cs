// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ExpressionTrees;

// Follows the calls C# makes to build a node back to the token that gives its type. Every step goes to an earlier
// instruction, so a node made in a loop ends too.
internal sealed class TreeNodeTypeReader(
    ICalledMethodResolver calledMethods,
    ITreeMethodReader treeMethods,
    Delegates.IDelegateInvokeResolver invokes,
    ISymbolFormatter symbols) : ITreeNodeTypeReader
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ITreeMethodReader _treeMethods = treeMethods ?? throw new ArgumentNullException(nameof(treeMethods));
    private readonly Delegates.IDelegateInvokeResolver _invokes = invokes ?? throw new ArgumentNullException(nameof(invokes));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public CliTypeIdentity? Read(TreeCode code, int instruction)
    {
        ArgumentNullException.ThrowIfNull(code);
        var type = NodeType(code, instruction);
        return type is null || type.ContainsGenericParameters ? null : type;
    }

    private CliTypeIdentity? NodeType(TreeCode code, int instruction) => code.Instructions[instruction] switch
    {
        // A lambda's parameters are made before its body and kept in locals.
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } =>
            code.SoleStores.TryGetValue(local, out var store) && store < instruction && code.Producer(store, 0) is { } stored
                ? NodeType(code, stored)
                : null,
        { Operation: CilOperation.Call } call => FactoryType(code, instruction, call),
        _ => null,
    };

    private CliTypeIdentity? FactoryType(TreeCode code, int index, CilInstruction call)
    {
        if (_calledMethods.Resolve(call) is not { } method || _symbols.Format(method.Definition.DeclaringType) != "System.Linq.Expressions.Expression")
        {
            return null;
        }
        // An argument by its place in the factory's signature.
        int? Argument(int position) => code.Producer(index, method.Signature.ParameterSignatureTypes.Length - 1 - position);
        return method.Definition.Name switch
        {
            "Parameter" => TypeOf(code, Argument(0)),
            "Constant" or "Convert" or "TypeAs" => TypeOf(code, Argument(1)),
            "Field" => FieldType(code, Argument(1)),
            "Property" => CalledMethod(code, Argument(1))?.Signature.ReturnSignatureType,
            "Call" => (CalledMethod(code, Argument(0)) ?? CalledMethod(code, Argument(1)))?.Signature.ReturnSignatureType,
            "ArrayIndex" => Child(code, Argument(0)) is { Shape: CliTypeShape.SzArray, ElementType: { } element } ? element : null,
            "Condition" => Child(code, Argument(1)),
            "Coalesce" => Child(code, Argument(0)),
            "Invoke" => Child(code, Argument(0)) is { } delegateType ? _invokes.Resolve(delegateType)?.Signature.ReturnSignatureType : null,
            _ => null,
        };
    }

    private CliTypeIdentity? Child(TreeCode code, int? node) => node is { } instruction ? Read(code, instruction) : null;

    // The method a cast instruction gives: TreeMethodReader reads back from the instruction after it.
    private MethodInstanceModel? CalledMethod(TreeCode code, int? cast) =>
        cast is { } instruction ? _treeMethods.Read(code.Instructions, instruction + 1) : null;

    // ldtoken T, then Type.GetTypeFromHandle.
    private CliTypeIdentity? TypeOf(TreeCode code, int? typeOf) =>
        typeOf is > 0 and var call && IsCall(code.Instructions[call], "System.Type", "GetTypeFromHandle") &&
        code.Instructions[call - 1] is { Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity { Value: var type } }
            ? type
            : null;

    // ldtoken of the field, and of its type where that is generic, then FieldInfo.GetFieldFromHandle.
    private CliTypeIdentity? FieldType(TreeCode code, int? field)
    {
        if (field is not > 0 || !IsCall(code.Instructions[field.Value], "System.Reflection.FieldInfo", "GetFieldFromHandle"))
        {
            return null;
        }
        var token = field.Value - 1;
        if (token > 0 && code.Instructions[token].Operation == CilOperation.LoadTypeToken)
        {
            token--;
        }
        return code.Instructions[token] is { Operation: CilOperation.LoadFieldToken, Operand: CilOperand.FieldInstance { Value: var instance } }
            ? instance.FieldType
            : null;
    }

    private bool IsCall(CilInstruction instruction, string typeName, string methodName) =>
        instruction.Operation == CilOperation.Call &&
        _calledMethods.Resolve(instruction) is { } method &&
        method.Definition.Name == methodName &&
        _symbols.Format(method.Definition.DeclaringType) == typeName;
}
