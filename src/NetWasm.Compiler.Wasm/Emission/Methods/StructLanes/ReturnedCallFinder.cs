// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

// `return Other(...)` of a value type both methods return in results: the call leaves the fields in the shape's lanes and
// the ret returns them from there. Through the call's temporary they would go to memory and back, and the method would
// need a frame for it. Nothing runs between the two but the method's exit, which takes no lanes.
internal sealed class ReturnedCallFinder(IStructResultCallClassifier results) : IReturnedCallFinder
{
    private readonly IStructResultCallClassifier _results = results ?? throw new ArgumentNullException(nameof(results));

    public ImmutableDictionary<int, int> Find(StructuredMethod method, StructResultShape shape)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(shape);
        var returned = ImmutableDictionary.CreateBuilder<int, int>();
        foreach (var block in method.Blocks.Values)
        {
            if (block.Exit is StructuredTerminalExit { Instruction: { Operation: CilOperation.Return } ret } &&
                block.Instructions is
                [
                    ..,
                {
                    Operation: CilOperation.Call or CilOperation.CallVirtual,
                    Operand: CilOperand.MethodInstance { Value: var called }
                } call
                ] &&
                called.Signature.ReturnSignatureType.CanonicalName == shape.Type.CanonicalName &&
                _results.ReturnsByConvention(called))
            {
                returned.Add(ret.Offset, call.Offset);
            }
        }
        return returned.ToImmutable();
    }
}
