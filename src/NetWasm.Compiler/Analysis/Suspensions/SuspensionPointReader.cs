// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Suspensions;

/// <summary>
/// The awaits of a lowered async method, which its body lists, and the states an iterator's body moves to: the C# compiler
/// makes an iterator a class whose fields its layout covers, and numbers the places it goes on from: from 1 up, or, where the
/// iterator is async, from -4 down. The numbers between mean that it runs, that it ended and, where it is async, that it has not
/// started.
/// </summary>
internal sealed class SuspensionPointReader(IPrecedingCodeReader code) : ISuspensionPointReader
{
    private const string State = "<>1__state";
    private const string Current = "<>2__current";
    private const int Running = -1;
    private const int NotStarted = -3;

    private readonly IPrecedingCodeReader _code = code ?? throw new ArgumentNullException(nameof(code));

    public ImmutableArray<SuspensionPoint> Read(CilMethodBody body, IFieldRepository fields)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(fields);
        var points = body.SuspensionPoints.ToBuilder();
        var state = 0;
        var yielded = "";
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var instruction = body.Instructions[index];
            if (instruction.Operand is CilOperand.ConstantI4 constant) state = constant.Value;
            if (instruction.Operation != CilOperation.StoreField) continue;
            var field = instruction.Operand is CilOperand.FieldInstance { Value.Definition: var generic } ? generic.Name
                : fields.GetField(CilOperands.FieldKey(instruction.Operand)).Name;
            if (field == Current) yielded = _code.Read(body, index);
            if (field != State) continue;
            if (state is < NotStarted or > Running) points.Add(new(state, yielded, ""));
            yielded = "";
        }
        return points.ToImmutable();
    }
}
