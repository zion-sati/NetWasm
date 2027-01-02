// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// The IL as C# wrote it: a call of GetType, ldtoken, GetTypeFromHandle and Type's equality, with nothing between.
internal sealed class ComparedTypeReader(ICalledMethodResolver calledMethods, ISymbolFormatter symbols) : IComparedTypeReader
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public CliTypeIdentity? Read(ImmutableArray<CilInstruction> instructions, int index) =>
        index + 3 < instructions.Length &&
        instructions[index + 1] is
        {
            Operation: CilOperation.LoadTypeToken,
            Operand: CilOperand.TypeIdentity { Value: { ContainsGenericParameters: false } compared },
        } &&
        Called(instructions[index]) is ("System.Object", "GetType") &&
        Called(instructions[index + 2]) is ("System.Type", "GetTypeFromHandle") &&
        Called(instructions[index + 3]) is ("System.Type", "op_Equality" or "op_Inequality")
            ? compared
            : null;

    private (string Type, string Name)? Called(CilInstruction instruction) =>
        instruction.Operation is CilOperation.Call or CilOperation.CallVirtual && _calledMethods.Resolve(instruction) is { } method
            ? (_symbols.Format(method.Definition.DeclaringType), method.Definition.Name)
            : null;
}
