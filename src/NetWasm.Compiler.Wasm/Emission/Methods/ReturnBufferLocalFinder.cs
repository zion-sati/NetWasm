// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal interface IReturnBufferLocalFinder
{
    // The value-type local the method builds and returns in the caller's return buffer, or null.
    ReturnBufferLocal? Find(StructuredMethod method, MethodRootMap roots);
}

// A method returning a value type writes it through the buffer its caller passes first. A method that builds the value
// in a local V and returns it copies V out at the ret, so V needs a value frame and the ret a copy. V lives in the buffer
// instead (its address is the function's first parameter, it needs no frame, and the ret copies nothing) where:
// - the method has one returning block (a method with another return keeps V in its frame: a limit kept for
//   simplicity, not needed for soundness);
// - every reference to V lies in the returning block, and the block returns V, either by `ldloc V` or by a view of V's
//   bytes as the return type, `ldloca V; call Unsafe.As<A, B>; ldobj B`, as CoreLib's Matrix4x4 and Matrix3x2 return
//   the Impl they build: A is V's type and B the return type, of one size, and neither holds a reference (nops between
//   the return and the ret change nothing);
// - every other reference takes V's address as the object of a field store, load or address, or for initobj or dup
//   (as nwc lowers `_current = default` into a dup of the field's address and a store of each of its fields), and a
//   field address so taken is used the same way within the field's bytes, so no address reaches anything that could
//   keep it;
// - each field load reads only bytes an earlier store or initobj wrote, and the stores and initobj write every byte of
//   V before the return, so the buffer holds what the frame would have, whatever the caller's buffer held before;
// - no safepoint holds V, so a collection never reads it.
// The buffer aliases nothing the method reads: a caller passes a temporary of its own for each call's result
// (ValueFrameLayoutPlanner reserves it apart from the arguments), so a store into V before the method's last read of
// an argument changes no argument.
internal sealed class ReturnBufferLocalFinder(IReturnedLocalReader returned, IReturnedLocalFillProver fills)
    : IReturnBufferLocalFinder
{
    private readonly IReturnedLocalReader _returned = returned ?? throw new ArgumentNullException(nameof(returned));
    private readonly IReturnedLocalFillProver _fills = fills ?? throw new ArgumentNullException(nameof(fills));

    public ReturnBufferLocal? Find(StructuredMethod method, MethodRootMap roots)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(roots);
        if (FindShape(method) is not { } found) return null;
        // A collection never reads V.
        if (roots.Safepoints.Values.Any(point => point.Roots.Concat(point.ConstructorCallRoots)
                .Any(source => source.Kind == RootSourceKind.Local && source.Index == found.Local)))
        {
            return null;
        }
        return found;
    }

    // The local's shape alone, without asking whether a collection reads it.
    private ReturnBufferLocal? FindShape(StructuredMethod method)
    {
        var signature = method.Header.MethodInstance?.Signature ?? method.Header.Method.Signature;
        if (signature.ReturnSignatureType.StackKind != CliValueKind.ValueType) return null;
        var returns = method.Blocks.Values
            .Where(static block => block.Exit is StructuredTerminalExit exit && exit.Instruction.Operation == CilOperation.Return)
            .Take(2)
            .ToArray();
        // ret sees exactly the value it returns (ECMA-335 III.3.56), so the returning block ends with V's value alone.
        if (returns is not [{ Exit: StructuredTerminalExit { Instruction: var ret } } home] ||
            _returned.Read(method, home.Instructions, signature.ReturnSignatureType) is not { } local ||
            method.Blocks.Values.Any(block => block != home &&
                block.Instructions.Any(instruction => CilOperandReader.RefersToLocal(instruction, local.Local))))
        {
            return null;
        }
        var instructions = home.Instructions;
        return _fills.Fills(method, instructions, local.Local, local.Tail, local.Type)
            ? new(local.Local, instructions[local.Load].Offset, ret.Offset)
            : null;
    }
}
