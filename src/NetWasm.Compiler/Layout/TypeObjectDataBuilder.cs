// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Layout;

// The Type objects of the types the selector picks, laid out as static data
// the way string literals are. The runtime adopts them at startup as those
// types' objects, so GetType returns the same object, and typeof needs neither
// an allocation nor a runtime call.
internal sealed class TypeObjectDataBuilder(
    ITypeFinder typeFinder,
    ReachableProgram program,
    ManagedTypeLayouts types,
    ITypeObjectSelector selector,
    WasmTargetLayout target,
    ManagedStaticDataBuildState state,
    IStaticDataAllocator allocator,
    ITypeObjectRunFinder runs) : ITypeObjectDataBuilder
{
    private readonly ITypeFinder _typeFinder = typeFinder ?? throw new ArgumentNullException(nameof(typeFinder));
    private readonly ReachableProgram _program = program ?? throw new ArgumentNullException(nameof(program));
    private readonly ManagedTypeLayouts _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly ITypeObjectSelector _selector = selector ?? throw new ArgumentNullException(nameof(selector));
    private readonly WasmTargetLayout _target = target ?? throw new ArgumentNullException(nameof(target));
    private readonly ManagedStaticDataBuildState _state = state ?? throw new ArgumentNullException(nameof(state));
    private readonly IStaticDataAllocator _allocator = allocator ?? throw new ArgumentNullException(nameof(allocator));
    private readonly ITypeObjectRunFinder _runs = runs ?? throw new ArgumentNullException(nameof(runs));

    public void Build()
    {
        // A GetType whose receiver's type is unknown reads the runtime's Type
        // object cache through this word before it asks the runtime. It stays
        // zero, with no data, until the runtime initializer stores the address.
        // An edit may add the first such GetType.
        if (_program.Numbers.TakesEdits || _program.Methods.Values.Concat(_program.ConstructedMethods.Values).Any(ReadsObjectType))
        {
            _state.TypeObjectCacheAddress = _allocator.Allocate(new(StaticDataKind.TypeObjectCache, ""), _target.ObjectReferenceSize,
                _target.ObjectReferenceAlignment);
        }
        var subjects = _selector.Select();
        if (subjects.Count == 0)
        {
            return;
        }

        var facade = _types.Objects.TryGetValue(_typeFinder.FindType(RuntimeTypeObjects.ClassName, "typeof or GetType").Key, out var layout)
            ? layout
            : throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.RuntimeContract,
                $"object layout for '{RuntimeTypeObjects.ClassName}' was not generated"));
        var size = ManagedTypeLayoutCompiler.Align(facade.Size, _target.ObjectReferenceAlignment);
        foreach (var (name, typeId) in subjects.OrderBy(static subject => subject.Name, StringComparer.Ordinal))
        {
            var bytes = new byte[size];
            BinaryPrimitives.WriteInt32LittleEndian(bytes, facade.TypeId.Value);
            BinaryPrimitives.WriteInt32LittleEndian(
                bytes.AsSpan(_target.ObjectHeaderSize),
                typeId);
            var address = _allocator.Allocate(new(StaticDataKind.TypeObject, name), size, _target.ObjectReferenceAlignment);
            _state.TypeObjects.Add(name, address);
            _state.Segments.Add(new DataSegment(address, [.. bytes]));
        }
        _state.TypeObjectRuns = _runs.Find(_state.TypeObjects.Values, size);
    }

    private static bool ReadsObjectType(ManagedMethodBody body) =>
        body.ControlFlow.Graph.Blocks
            .SelectMany(static block => block.Instructions)
            .Any(static instruction => instruction.Operation == CilOperation.GetObjectType &&
                !CilTypeMaterialization.UsesStaticTypeObject(instruction));
}
