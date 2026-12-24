// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

internal sealed class TypeTestInstructionEmitter(
    ITargetLayout layouts,
    IAddressInstructionEmitter addresses,
    ITypeLayoutProvider typeLayouts,
    ICilTypeOperandResolver types,
    IRuntimeImportResolver runtimeImports,
    IImplicitExceptionEmitter exceptions,
    INullableTypeResolver nullableTypes) :
    InstructionCommandProvider,
    ITypeTestEmitter
{
    public override ImmutableArray<InstructionCommand> Commands =>
    [
        Command(CilOperation.CastClass, (request, code) => Test(request, code, false)),
        Command(CilOperation.IsInstance, (request, code) => Test(request, code, true)),
    ];

    private static InstructionCommand Command(
        CilOperation operation,
        Action<InstructionEmissionRequest, IWasmInstructionWriter> emit) => new(
        operation,
        InstructionFamily.AllocationBoxingTypes,
        emit);

    public void Test(
        InstructionEmissionRequest request, IWasmInstructionWriter code,
        bool returnNullOnFailure)
    {
        var value = request.Stack.Count - 1;
        var valueLocal = GetStackLocal(
            request.Context,
            value,
            CliValueKind.ManagedReference);
        var caller = request.Header.MethodInstance?.CanonicalName;
        var key = caller is null
            ? string.Empty
            : $"{caller}@{request.Instruction.Offset:x8}";
        if (caller is null || !request.Target.TypeTestSites.TryGetValue(key, out var site))
        {
            EmitRuntimeTest(
                code,
                request.Instruction,
                request.Header.MethodInstance,
                valueLocal,
                returnNullOnFailure, request.Context.ManagedThrowFunction, request.Target.RuntimeImportSelection);
            return;
        }
        var runs = Runs(site, out var shared);
        // The checked mode stops at any access of address 0, so its tests keep the guard.
        if (returnNullOnFailure && shared.Count == 0 && !request.Target.RuntimeImportSelection.IncludeCheckedAccess)
        {
            EmitUnguardedInstanceTest(code, request.Context, valueLocal, runs);
            return;
        }
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)(valueLocal))));
        EmitReferenceEqualZero(code);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        if (runs.Count == 0 && shared.Count == 0)
        {
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(0)));
        }
        else
        {
            var typeId = request.Context.NumericTemporaryI4Second;
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)(valueLocal))));
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Load, WasmInstructionOperand.Memory(2, (uint)(0))));
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)typeId)));
            if (runs.Count == 0)
            {
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(0)));
            }
            else
            {
                EmitMembership(code, typeId, runs, 0, runs.Count);
            }
            // A shared array matches where the element in its header does, which the runtime checks.
            foreach (var sharedTypeId in shared)
            {
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)typeId)));
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(sharedTypeId)));
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Equal));
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(0x7f)));
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)valueLocal)));
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(
                    typeLayouts.GetObjectLayout(nullableTypes.Resolve(site.TargetType) ?? site.TargetType).TypeId)));
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)(
                    runtimeImports.Resolve(RuntimeImportSymbol.IsAssignableShared, request.Target.RuntimeImportSelection)))));
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.Else));
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(0)));
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Or));
            }
        }
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        EmitFailedTest(code, valueLocal, returnNullOnFailure, request.Context.ManagedThrowFunction);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    // isinst needs no branch on null when its test calls nothing: the type id is read from null as from an object
    // (address 0 is always in the memory, whatever it holds), and a failed test stores null, which null already is. So
    // the value is kept or cleared by its type alone, with a select: a branch over the clear is taken by every test that
    // matches where the engine lays the clear on the fall-through (Cranelift on aarch64), and the optimizer leaves
    // `if (!match) value = null` a branch. The guard on null had cost a taken branch per test the same way. castclass
    // keeps the guard, as null passes it without a throw, and so does a test that asks the runtime about a shared array,
    // which reads through the object.
    private void EmitUnguardedInstanceTest(
        IWasmInstructionWriter code, MethodEmissionContext context, int valueLocal, List<(int First, int Last)> runs)
    {
        if (runs.Count == 0)
        {
            EmitFailedTest(code, valueLocal, returnNullOnFailure: true, context.ManagedThrowFunction);
            return;
        }
        var typeId = context.NumericTemporaryI4Second;
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)(valueLocal))));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Load, WasmInstructionOperand.Memory(2, (uint)(0))));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)typeId)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)(valueLocal))));
        addresses.Emit(code, 0);
        EmitMembership(code, typeId, runs, 0, runs.Count);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Select));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)(valueLocal))));
    }

    // The matching type ids as runs of consecutive ids, in order. The ids from
    // the target's through its last subtype's are the types derived from it,
    // so where matching ids fall among them that interval is one run: a type
    // in it that the program never allocates is never an object's type, and
    // would match if it were. Matches outside it, by array covariance or
    // variance, keep their own runs.
    //
    // A shared array (SharedArrayShapes) may match only by the element in its header, so its id joins no run unless
    // the target's subtype interval holds it; the rest are returned in shared for the runtime to check.
    private List<(int First, int Last)> Runs(TypeTestSiteModel site, out List<int> shared)
    {
        // Layouts are asked in the order the unit records them: the unshared types', the target's, the shared types'.
        var matches = new List<(int First, int Last)>(site.MatchingTypes.Length + 1);
        List<CliTypeIdentity>? sharedTypes = null;
        foreach (var type in site.MatchingTypes)
        {
            if (SharedArrayShapes.IsShared(type))
            {
                (sharedTypes ??= []).Add(type);
                continue;
            }
            var id = typeLayouts.GetObjectLayout(type).TypeId;
            matches.Add((id, id));
        }
        var target = nullableTypes.Resolve(site.TargetType) ?? site.TargetType;
        var interval = (First: 1, Last: 0);
        if (typeLayouts.GetObjectLayout(target, out var layout) && layout.LastSubtypeId >= layout.TypeId &&
            matches.Exists(match => match.First >= layout.TypeId && match.First <= layout.LastSubtypeId))
        {
            interval = (layout.TypeId, layout.LastSubtypeId);
            matches.Add(interval);
        }
        shared = [];
        foreach (var type in sharedTypes ?? [])
        {
            var id = typeLayouts.GetObjectLayout(type).TypeId;
            if (id < interval.First || id > interval.Last) shared.Add(id);
        }
        // Sorted by first id, the matches merge into the same runs whatever order equal starts take.
        matches.Sort(static (left, right) => left.First.CompareTo(right.First));
        var runs = new List<(int First, int Last)>();
        foreach (var (first, last) in matches)
        {
            if (runs.Count != 0 && first <= runs[^1].Last + 1)
            {
                runs[^1] = (runs[^1].First, Math.Max(runs[^1].Last, last));
            }
            else
            {
                runs.Add((first, last));
            }
        }
        return runs;
    }

    // An interface or a widely derived class matches many types, so a test
    // against each one ran every comparison. A few runs are still tested
    // together; more are searched, halving them at each branch, so a test
    // takes a branch per halving and one range check.
    private const int LinearRuns = 4;

    private static void EmitMembership(
        IWasmInstructionWriter code, int typeId, List<(int First, int Last)> runs, int start, int end)
    {
        if (end - start <= LinearRuns)
        {
            for (var index = start; index < end; index++)
            {
                var (first, last) = runs[index];
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)typeId)));
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(first)));
                if (first == last)
                {
                    code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Equal));
                }
                else
                {
                    code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Subtract));
                    code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(last - first + 1)));
                    code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32LessThanUnsigned));
                }
                if (index != start)
                {
                    code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Or));
                }
            }
            return;
        }
        var middle = start + (end - start) / 2;
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)typeId)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(runs[middle].First)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32LessThanUnsigned));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(0x7f)));
        EmitMembership(code, typeId, runs, start, middle);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Else));
        EmitMembership(code, typeId, runs, middle, end);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private void EmitRuntimeTest(
        IWasmInstructionWriter code,
        CilInstruction instruction,
        MethodInstanceModel? method,
        int valueLocal,
        bool returnNullOnFailure,
        OptionalFunctionIndex throwFunction,
        RuntimeImportSelection selection)
    {
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)(valueLocal))));
        EmitReferenceEqualZero(code);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)(valueLocal))));
        var target = types.Resolve(instruction, method);
        var membershipTarget = nullableTypes.Resolve(target) ?? target;
        var targetTypeId = typeLayouts.GetObjectLayout(membershipTarget).TypeId;
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(targetTypeId)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)(runtimeImports.Resolve(selection.IsAssignable, selection)))));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        EmitFailedTest(code, valueLocal, returnNullOnFailure, throwFunction);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private void EmitFailedTest(
        IWasmInstructionWriter code,
        int valueLocal,
        bool returnNullOnFailure,
        OptionalFunctionIndex throwFunction)
    {
        if (returnNullOnFailure)
        {
            addresses.Emit(code, 0);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)(valueLocal))));
        }
        else
        {
            exceptions.Emit(code, ManagedExceptionKind.InvalidCast, throwFunction);
        }
    }

    private void EmitReferenceEqualZero(IWasmInstructionWriter code)
    {
        addresses.Emit(code, AddressOperation.EqualZero);
    }

    private int GetStackLocal(
        MethodEmissionContext context,
        int slot,
        CliValueKind type) => WasmLocalLayoutPlanner.GetEvaluationStackLocal(
        context.StackLocals,
        slot,
        type,
        layouts.Target);
}
