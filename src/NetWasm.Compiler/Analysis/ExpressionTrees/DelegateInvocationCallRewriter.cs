// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ExpressionTrees;

// Expression.Invoke of a node whose delegate type the code that builds it tells calls InvokedDelegates.Invoke<TDelegate>,
// which describes the type's Invoke. Any other call stays, and throws PlatformNotSupportedException unless the node is a
// lambda or another tree describes the type.
internal sealed class DelegateInvocationCallRewriter(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IStackSlotOriginAnalyzer origins,
    TypeFacts.ISoleStoreFinder soleStores,
    ICalledMethodResolver calledMethods,
    ITreeNodeTypeReader nodeTypes,
    Delegates.IDelegateInvokeResolver invokes,
    ITypedTreeMethodResolver typedMethods,
    ISymbolFormatter symbols) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IStackSlotOriginAnalyzer _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly TypeFacts.ISoleStoreFinder _soleStores = soleStores ?? throw new ArgumentNullException(nameof(soleStores));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ITreeNodeTypeReader _nodeTypes = nodeTypes ?? throw new ArgumentNullException(nameof(nodeTypes));
    private readonly Delegates.IDelegateInvokeResolver _invokes = invokes ?? throw new ArgumentNullException(nameof(invokes));
    private readonly ITypedTreeMethodResolver _typedMethods = typedMethods ?? throw new ArgumentNullException(nameof(typedMethods));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!body.Instructions.Any(IsFactoryCall))
        {
            return body;
        }
        var validated = _stacks.Validate(_graphs.Build(body));
        var origins = _origins.Analyze(validated);
        var code = new TreeCode(validated, origins, _soleStores.Find(validated, origins));
        var instructions = body.Instructions.ToBuilder();
        var changed = false;
        for (var index = 0; index < instructions.Count; index++)
        {
            if (!IsFactoryCall(instructions[index]) ||
                code.Producer(index, depth: 1) is not { } node ||
                _nodeTypes.Read(code, node) is not { } delegateType ||
                _invokes.Resolve(delegateType) is null)
            {
                continue;
            }
            instructions[index] = instructions[index] with
            {
                Operand = new CilOperand.MethodInstance(_typedMethods.Resolve(DelegateInvocationBodyRewriter.InvokedDelegates, "Invoke", delegateType)),
            };
            changed = true;
        }
        return changed ? body with { Instructions = instructions.ToImmutable() } : body;
    }

    private bool IsFactoryCall(CilInstruction instruction) =>
        instruction.Operation == CilOperation.Call &&
        _calledMethods.Resolve(instruction) is { Definition: { Name: "Invoke" } method } called &&
        called.Signature.ParameterSignatureTypes is [_, { Shape: CliTypeShape.SzArray }] &&
        _symbols.Format(method.DeclaringType) == "System.Linq.Expressions.Expression";
}
