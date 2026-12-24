// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using System;
using NetWasm.Compiler.Analysis.Constants.SpanParameters;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal sealed class ReliedArgumentFinder(ISpanAddressReadDecider spanAddresses) : IReliedArgumentFinder
{
    private readonly ISpanAddressReadDecider _spanAddresses = spanAddresses ?? throw new ArgumentNullException(nameof(spanAddresses));

    public ReliedArguments Find(ManagedMethodBody method, HashSet<ScalarConstant>?[] inputs)
    {
        // An instance method's argument 0 is its receiver; the collected constants are its declared parameters.
        var receiver = method.Method.FirstParameterArgument;
        var instructions = method.Body.Instructions;
        var values = (HashSet<ScalarConstant>?[])inputs.Clone();
        var stored = new HashSet<int>();
        for (var position = 0; position < instructions.Length; position++)
        {
            if (instructions[position] is not { Operation: CilOperation.LoadArgumentAddress or CilOperation.StoreArgument, Operand: CilOperand.Index index } ||
                (uint)(index.Value - receiver) >= (uint)values.Length) continue;
            if (instructions[position].Operation == CilOperation.StoreArgument) stored.Add(index.Value);
            else if (!_spanAddresses.ReadsOnly(instructions, position)) values[index.Value - receiver] = null;
        }
        // What the rewrite may rely on: the loads no store reaches read a stored parameter's value too.
        return new(values, [.. values.Select(static set => set is null ? null : new HashSet<ScalarConstant>(set))], stored);
    }
}
