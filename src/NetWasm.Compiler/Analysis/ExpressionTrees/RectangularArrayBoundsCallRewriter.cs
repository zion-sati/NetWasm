// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ExpressionTrees;

// C# builds `new T[a, b]`, in an expression tree, as Expression.NewArrayBounds(typeof(T), new Expression[] { a, b }), whose
// array type would be found and created at run time. With the element type and the number of dimensions known here, the call
// becomes RectangularArrayBounds.Create<T[,]>, so the program keeps that array type and no other.
internal sealed class RectangularArrayBoundsCallRewriter(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IStackSlotOriginAnalyzer origins,
    ICalledMethodResolver calledMethods,
    ITypedTreeMethodResolver typedMethods,
    ISymbolFormatter symbols) : IMethodRewriteRule
{
    private const string FactoryType = "System.Linq.Expressions.RectangularArrayBounds";

    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IStackSlotOriginAnalyzer _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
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
        var producers = _origins.Analyze(validated);
        var instructions = body.Instructions.ToBuilder();
        var changed = false;
        for (var index = 0; index < instructions.Count; index++)
        {
            if (!IsFactoryCall(instructions[index]) ||
                !validated.InstructionEntryStacks.TryGetValue(instructions[index].Offset, out var stack) ||
                ElementType(Producer(index, stack.Length - 2)) is not { } elementType ||
                Dimensions(Producer(index, stack.Length - 1)) is not (> 1 and var dimensions))
            {
                continue;
            }
            instructions[index] = instructions[index] with
            {
                Operand = new CilOperand.MethodInstance(_typedMethods.Resolve(FactoryType, "Create", CliTypeIdentity.Array(elementType, dimensions))),
            };
            changed = true;
        }
        return changed ? body with { Instructions = instructions.ToImmutable() } : body;

        int? Producer(int instruction, int slot) => producers.Producer(body.Instructions[instruction].Offset, slot);

        // ldtoken T, then Type.GetTypeFromHandle. There is no array of void, and the call itself throws for one.
        CliTypeIdentity? ElementType(int? typeOf) =>
            typeOf is > 0 and var call && IsCall(body.Instructions[call], "System.Type", "GetTypeFromHandle") &&
            body.Instructions[call - 1] is { Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity { Value: { ContainsGenericParameters: false, StackKind: not CliValueKind.Void } type } }
                ? type
                : null;

        // The length of the array of bounds, which each element's store has duplicated.
        int? Dimensions(int? array)
        {
            while (array is { } copy && body.Instructions[copy].Operation == CilOperation.Duplicate)
            {
                array = Producer(copy, validated.InstructionEntryStacks[body.Instructions[copy].Offset].Length - 1);
            }
            return array is > 0 and var creation && body.Instructions[creation].Operation == CilOperation.NewArray &&
                body.Instructions[creation - 1] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var length } }
                    ? length
                    : null;
        }
    }

    private bool IsFactoryCall(CilInstruction instruction) =>
        IsCall(instruction, "System.Linq.Expressions.Expression", "NewArrayBounds") &&
        _calledMethods.Resolve(instruction)!.Signature.ParameterSignatureTypes[1].Shape == CliTypeShape.SzArray;

    private bool IsCall(CilInstruction instruction, string typeName, string methodName) =>
        instruction.Operation == CilOperation.Call &&
        _calledMethods.Resolve(instruction) is { } method &&
        method.Definition.Name == methodName &&
        _symbols.Format(method.Definition.DeclaringType) == typeName;
}
