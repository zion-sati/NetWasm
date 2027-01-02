// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ExpressionTrees;

// The body of InvokedDelegates.Run<TDelegate>, the call of a method without one, becomes the call of TDelegate's Invoke
// with each argument unboxed from the array, and the boxed result. A delegate type a tree can't invoke, one with a parameter
// that the array can't hold, as one passed by reference, or such a result, throws.
internal sealed class DelegateInvocationBodyRewriter(
    ICalledMethodResolver calledMethods,
    Delegates.IDelegateInvokeResolver invokes,
    MemberExecution.ISupportedParameterChecker values,
    ITypedTreeMethodResolver typedMethods,
    ISymbolFormatter symbols) : IMethodRewriteRule
{
    internal const string InvokedDelegates = "System.Linq.Expressions.InvokedDelegates";
    private static readonly CilOperand None = new CilOperand.None();

    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly Delegates.IDelegateInvokeResolver _invokes = invokes ?? throw new ArgumentNullException(nameof(invokes));
    private readonly MemberExecution.ISupportedParameterChecker _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly ITypedTreeMethodResolver _typedMethods = typedMethods ?? throw new ArgumentNullException(nameof(typedMethods));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.Instructions is not
            [
            { Operation: CilOperation.LoadArgument } receiver, { Operation: CilOperation.LoadArgument } arguments, var call,
            { Operation: CilOperation.Return } @return,
            ] ||
            DelegateType(call) is not { } delegateType)
        {
            return body;
        }
        if (_invokes.Resolve(delegateType) is not { } invoke || !invoke.Signature.ParameterSignatureTypes.All(_values.Check) ||
            invoke.Signature.ReturnSignatureType.StackKind != CliValueKind.Void && !_values.Check(invoke.Signature.ReturnSignatureType))
        {
            return body with
            {
                Instructions = body.Instructions.SetItem(2, call with
                {
                    Operand = new CilOperand.MethodInstance(_typedMethods.Resolve(InvokedDelegates, "RunUnsupported", delegateType)),
                }),
            };
        }
        var parameters = invoke.Signature.ParameterSignatureTypes;
        var result = invoke.Signature.ReturnSignatureType;
        var instructions = ImmutableArray.CreateBuilder<CilInstruction>();
        Add(receiver.Operation, receiver.Operand);
        Add(CilOperation.CastClass, new CilOperand.TypeIdentity(delegateType));
        for (var index = 0; index < parameters.Length; index++)
        {
            Add(arguments.Operation, arguments.Operand);
            Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(index));
            Add(CilOperation.LoadArrayElementReference, None);
            Add(CilOperation.UnboxAny, new CilOperand.TypeIdentity(parameters[index]));
        }
        Add(CilOperation.CallVirtual, new CilOperand.MethodInstance(invoke));
        if (result.StackKind == CliValueKind.Void)
        {
            Add(CilOperation.LoadNull, None);
        }
        else if (result.StackKind != CliValueKind.ManagedReference)
        {
            Add(CilOperation.Box, new CilOperand.TypeIdentity(result));
        }
        Add(@return.Operation, @return.Operand);
        // The last argument's array and index are above the delegate and the arguments before it.
        return body with { Instructions = instructions.ToImmutable(), MaxStack = parameters.Length + 2 };

        // The method has no other instruction, so its offsets can start anew.
        void Add(CilOperation operation, CilOperand operand) =>
            instructions.Add(new(instructions.Count, instructions.Count + 1, operation, operand));
    }

    private CliTypeIdentity? DelegateType(CilInstruction instruction) =>
        instruction.Operation == CilOperation.Call &&
        _calledMethods.Resolve(instruction) is { Definition: { Name: "RunInvoke" } method, MethodArguments: [{ ContainsGenericParameters: false } type] } &&
        _symbols.Format(method.DeclaringType) == InvokedDelegates
            ? type
            : null;
}
