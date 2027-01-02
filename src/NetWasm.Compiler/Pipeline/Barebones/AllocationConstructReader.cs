// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;

namespace NetWasm.Compiler.Pipeline.Barebones;

// Only `new` of a class or an array allocates in a barebones program, so that what to delete is in its source: it may make no box,
// delegate, closure or iterator, and call nothing that does. A string literal is static data, and a struct lives where it is
// declared.
internal sealed class AllocationConstructReader(
    ICalledMethodResolverFactory calledMethods,
    ITypeOperandResolverFactory typeOperands,
    IRuntimeAllocationSafepointClassifier runtimeAllocations,
    INewObjectDescriber newObjects,
    IBoxDescriber boxes,
    ITypeDisplayNamer names) : IBarebonesConstructReader
{
    private readonly ICalledMethodResolverFactory _calledMethods =
        calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ITypeOperandResolverFactory _typeOperands =
        typeOperands ?? throw new ArgumentNullException(nameof(typeOperands));
    private readonly IRuntimeAllocationSafepointClassifier _runtimeAllocations =
        runtimeAllocations ?? throw new ArgumentNullException(nameof(runtimeAllocations));
    private readonly INewObjectDescriber _newObjects = newObjects ?? throw new ArgumentNullException(nameof(newObjects));
    private readonly IBoxDescriber _boxes = boxes ?? throw new ArgumentNullException(nameof(boxes));
    private readonly ITypeDisplayNamer _names = names ?? throw new ArgumentNullException(nameof(names));

    public IEnumerable<BarebonesConstruct> Read(CilMethodBody body, ProgramReachability program, CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(program);
        var calls = _calledMethods.Create(program.Methods, program.MethodInstances, program.Symbols);
        var types = _typeOperands.Create(program.Identities);
        var instructions = body.Instructions;
        for (var index = 0; index < instructions.Length; index++)
        {
            // An exception made to be thrown is one fault, the throw's.
            if (index + 1 < instructions.Length && instructions[index + 1].Operation == CilOperation.Throw)
                continue;
            if (Describe(instructions[index], body.MethodInstance, program, calls, types) is { } description)
                yield return new(instructions[index].SourceOffset, description);
        }
    }

    private string? Describe(
        CilInstruction instruction,
        MethodInstanceModel? method,
        ProgramReachability program,
        ICalledMethodResolver calls,
        ITypeOperandResolver types)
    {
        string Operand() => _names.Name(types.Resolve(instruction, method));
        return instruction.Operation switch
        {
            CilOperation.NewObject when calls.Resolve(instruction) is { DeclaringType: var type } =>
                type.IsValueType ? null : _newObjects.Describe(type, program),
            CilOperation.Box when types.Resolve(instruction, method) is var type =>
                type.IsValueType ? _boxes.Describe(type, program) : null,
            CilOperation.NewRectangularArray or CilOperation.NewBoundedRectangularArray => $"new {Operand()} (an array)",
            CilOperation.GetObjectType => "GetType()",
            CilOperation.Call or CilOperation.CallVirtual when calls.Resolve(instruction) is { Definition.Name: "<Clone>$", DeclaringType: var type } =>
                $"`with` on the record class {_names.Name(type)}, which makes a new object: make {_names.Name(type)} a record struct, or create the object with new",
            CilOperation.Call or CilOperation.CallVirtual when calls.Resolve(instruction) is { Definition.HasBody: false } called &&
                _runtimeAllocations.Classify(called) => $"a call of {program.Symbols.Format(called.Definition)}, which allocates",
            _ => null,
        };
    }
}
