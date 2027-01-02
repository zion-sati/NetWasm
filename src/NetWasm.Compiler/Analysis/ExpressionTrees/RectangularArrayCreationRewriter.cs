// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ExpressionTrees;

// A method that returns RectangularArrayFactory.Create<T[,]>(lengths) of its own argument loads each length from it
// instead, then creates the array with newobj T[,].
internal sealed class RectangularArrayCreationRewriter(ICalledMethodResolver calledMethods, ISymbolFormatter symbols) : IMethodRewriteRule
{
    private static readonly CilOperand Length = new CilOperand.TypeIdentity(CliTypeIdentity.Primitive("i4", CliValueKind.I4));

    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.Instructions is not [{ Operation: CilOperation.LoadArgument } lengths, var call, { Operation: CilOperation.Return } @return] ||
            CreatedType(call) is not { } arrayType)
        {
            return body;
        }
        var instructions = ImmutableArray.CreateBuilder<CilInstruction>();
        for (var dimension = 0; dimension < arrayType.ArrayRank; dimension++)
        {
            Add(lengths.Operation, lengths.Operand);
            Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(dimension));
            Add(CilOperation.LoadArrayElement, Length);
        }
        Add(CilOperation.NewRectangularArray, new CilOperand.TypeIdentity(arrayType));
        Add(@return.Operation, @return.Operand);
        // The last length's array and index are above the lengths before it.
        return body with { Instructions = instructions.ToImmutable(), MaxStack = arrayType.ArrayRank + 1 };

        // The method has no other instruction, so its offsets can start anew.
        void Add(CilOperation operation, CilOperand operand) =>
            instructions.Add(new(instructions.Count, instructions.Count + 1, operation, operand));
    }

    private CliTypeIdentity? CreatedType(CilInstruction instruction) =>
        instruction.Operation == CilOperation.Call &&
        _calledMethods.Resolve(instruction) is { Definition: { Name: "Create" } method, MethodArguments: [{ Shape: CliTypeShape.Array } arrayType] } &&
        _symbols.Format(method.DeclaringType) == "System.Linq.Expressions.Interpreter.RectangularArrayFactory"
            ? arrayType
            : null;
}
