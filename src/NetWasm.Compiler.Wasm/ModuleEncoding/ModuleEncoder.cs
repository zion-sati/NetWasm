// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.ModuleEncoding;

public sealed class ModuleEncoder : IModuleEncoder
{
    private static readonly byte[] Header =
        [0x00, 0x61, 0x73, 0x6d, 0x01, 0x00, 0x00, 0x00];

    // A wasm32 memory stops one page short of 4 GiB: the byref null-check planner proves an address up to 64 KiB above
    // one an access reached non-null (AddressWitnesses), which holds while the memory ends 64 KiB or more below 2^32. A
    // wasm64 memory ends far below 2^64.
    private const uint Wasm32MaximumPages = 65_535;

    private readonly IUnsignedLeb128Encoder _unsigned;
    private readonly IUnsignedLeb12864Encoder _unsigned64;
    private readonly ISignedLeb128Encoder _signed;
    private readonly ISignedLeb12864Encoder _signed64;
    private readonly IUtf8StringEncoder _utf8;
    private readonly IWasmSectionWriter _sections;
    private readonly IFunctionInlineAnnotationWriter _inlineAnnotations;
    private readonly IWasmFunctionLimitValidator _functionLimits;
    private readonly Func<WasmBinaryBuffer, IWasmBinaryWriter> _writerFactory;
    private readonly Func<WasmBinaryBuffer, IWasmBinarySnapshotReader>
        _snapshotReaderFactory;
    private readonly Func<IWasmBinaryWriter, IWasmInstructionWriter>
        _instructionWriterFactory;

    public ModuleEncoder(
        IUnsignedLeb128Encoder unsignedEncoder,
        IUnsignedLeb12864Encoder unsigned64Encoder,
        ISignedLeb128Encoder signedEncoder,
        ISignedLeb12864Encoder signed64Encoder,
        IUtf8StringEncoder utf8,
        IWasmSectionWriter sections,
        Func<WasmBinaryBuffer, IWasmBinaryWriter> writerFactory,
        Func<WasmBinaryBuffer, IWasmBinarySnapshotReader> snapshotReaderFactory,
        Func<IWasmBinaryWriter, IWasmInstructionWriter> instructionWriterFactory,
        IFunctionInlineAnnotationWriter inlineAnnotations,
        IWasmFunctionLimitValidator functionLimits)
    {
        ArgumentNullException.ThrowIfNull(unsignedEncoder);
        ArgumentNullException.ThrowIfNull(unsigned64Encoder);
        ArgumentNullException.ThrowIfNull(signedEncoder);
        ArgumentNullException.ThrowIfNull(signed64Encoder);
        ArgumentNullException.ThrowIfNull(utf8);
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentNullException.ThrowIfNull(writerFactory);
        ArgumentNullException.ThrowIfNull(snapshotReaderFactory);
        ArgumentNullException.ThrowIfNull(instructionWriterFactory);
        ArgumentNullException.ThrowIfNull(inlineAnnotations);
        ArgumentNullException.ThrowIfNull(functionLimits);
        _unsigned = unsignedEncoder;
        _unsigned64 = unsigned64Encoder;
        _signed = signedEncoder;
        _signed64 = signed64Encoder;
        _utf8 = utf8;
        _sections = sections;
        _writerFactory = writerFactory;
        _snapshotReaderFactory = snapshotReaderFactory;
        _instructionWriterFactory = instructionWriterFactory;
        _inlineAnnotations = inlineAnnotations;
        _functionLimits = functionLimits;
    }

    public byte[] Encode(WasmModuleBuildRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.FunctionImports);
        if (request.DefinedMemory is null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(request.MemoryImportModule);
            ArgumentException.ThrowIfNullOrWhiteSpace(request.MemoryImportName);
        }
        ArgumentNullException.ThrowIfNull(request.Functions);
        ArgumentNullException.ThrowIfNull(request.Exports);
        ArgumentNullException.ThrowIfNull(request.DataSegments);

        List<WasmFunctionType> types = [.. request.Table?.CallTypes ?? []];
        int InternType(WasmFunctionType type)
        {
            ArgumentNullException.ThrowIfNull(type);
            var existing = types.FindIndex(candidate => candidate.SameAs(type));
            if (existing >= 0)
            {
                return existing;
            }
            types.Add(type);
            return types.Count - 1;
        }

        var importTypes = request.FunctionImports
            .Select(import => InternType(import.Type))
            .ToArray();
        var functionTypes = request.Functions
            .Select(function => InternType(function.Type))
            .ToArray();
        int? exceptionTagType = request.IncludeManagedExceptionTag
            ? InternType(WasmFunctionType.Create(
                CliValueKind.Void,
                CliValueKind.ManagedReference))
            : null;

        var moduleBuffer = new WasmBinaryBuffer();
        var module = _writerFactory(moduleBuffer);
        module.Write(Header);
        var targetLayout = WasmTargetLayout.For(request.Target);
        WriteTypeSection(module, types, targetLayout);
        if (request.DefinedMemory is null || request.FunctionImports.Count != 0)
        {
            WriteImportSection(module, request, importTypes, targetLayout);
        }
        WriteFunctionSection(module, functionTypes);
        if (request.Table is { } table && request.SharedStorage is null)
        {
            WriteTableSection(module, table, targetLayout);
        }
        if (request.DefinedMemory is { } memory)
        {
            WriteMemorySection(module, memory, targetLayout);
        }
        if (exceptionTagType is int tagType)
        {
            WriteTagSection(module, tagType);
        }
        if (request.DefinedMemory?.StackPointer is { } stackPointer)
        {
            WriteStackPointerSection(module, stackPointer, targetLayout);
        }
        WriteExportSection(module, request.Exports);
        if (request.StartFunction is { } start)
        {
            WriteStartSection(module, start);
        }
        if (request.Table is { Functions.IsEmpty: false } filled)
        {
            WriteElementSection(module, filled.Functions, targetLayout);
        }
        WriteCodeSection(module, request.Functions);
        if (request.DataSegments.Count != 0)
        {
            WriteDataSection(module, request.DataSegments, targetLayout);
        }
        if (request.IncludeNameSection)
        {
            WriteNameSection(module, request.FunctionImports, request.Functions);
        }
        _inlineAnnotations.Write(module, request.Functions, request.FunctionImports.Count);
        return _snapshotReaderFactory(moduleBuffer).Read();
    }

    private void WriteTagSection(IWasmBinaryWriter module, int typeIndex)
    {
        var payloadBuffer = new WasmBinaryBuffer();
        var payload = _writerFactory(payloadBuffer);
        _unsigned.Encode(payload, 1);
        payload.Write([0x00]);
        _unsigned.Encode(payload, (uint)typeIndex);
        _sections.Write(module, 13, _snapshotReaderFactory(payloadBuffer).Read());
    }

    private void WriteTypeSection(
        IWasmBinaryWriter module,
        List<WasmFunctionType> types,
        WasmTargetLayout target)
    {
        var payloadBuffer = new WasmBinaryBuffer();
        var payload = _writerFactory(payloadBuffer);
        _unsigned.Encode(payload, (uint)types.Count);
        foreach (var type in types)
        {
            payload.Write([0x60]);
            _unsigned.Encode(payload, (uint)type.Parameters.Length);
            foreach (var parameter in type.Parameters)
            {
                if (parameter == CliValueKind.Void)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(types),
                        parameter,
                        "Void is not a Wasm value type.");
                }
                payload.Write([(byte)WasmValueTypes.FromCli(parameter, target)]);
            }
            if (type.Result == CliValueKind.Void && !type.MoreResults.IsEmpty ||
                type.MoreResults.Contains(CliValueKind.Void))
            {
                throw new ArgumentOutOfRangeException(nameof(types), type, "A function's results are Wasm value types.");
            }
            var results = type.Results;
            _unsigned.Encode(payload, (uint)results.Length);
            foreach (var result in results) payload.Write([(byte)WasmValueTypes.FromCli(result, target)]);
        }
        _sections.Write(module, 1, _snapshotReaderFactory(payloadBuffer).Read());
    }

    private void WriteImportSection(
        IWasmBinaryWriter module,
        WasmModuleBuildRequest request,
        int[] typeIndices,
        WasmTargetLayout target)
    {
        var imports = request.FunctionImports;
        var importsMemory = request.DefinedMemory is null;
        var sharedTable = request.SharedStorage is null ? null : request.Table;
        var payloadBuffer = new WasmBinaryBuffer();
        var payload = _writerFactory(payloadBuffer);
        _unsigned.Encode(payload, (uint)imports.Count + (importsMemory ? 1u : 0u) +
            (request.SharedStorage is null ? 0u : 1u) + (sharedTable is null ? 0u : 1u));
        for (var index = 0; index < imports.Count; index++)
        {
            _utf8.Encode(payload, imports[index].Module);
            _utf8.Encode(payload, imports[index].Name);
            payload.Write([0x00]);
            _unsigned.Encode(payload, (uint)typeIndices[index]);
        }
        if (importsMemory)
        {
            WriteMemoryImport(payload, request, target);
        }
        if (request.SharedStorage is { } shared)
        {
            _utf8.Encode(payload, shared.Module);
            _utf8.Encode(payload, shared.StackPointer);
            // A mutable global of the target's address type.
            payload.Write([0x03, (byte)WasmValueTypes.FromCli(CliValueKind.NativeInt, target), 0x01]);
            if (sharedTable is not null)
            {
                _utf8.Encode(payload, shared.Module);
                _utf8.Encode(payload, shared.Table);
                // A table of functions with at least the elements the module fills.
                payload.Write([0x01, 0x70, target.UsesMemory64 ? (byte)0x04 : (byte)0x00]);
                _unsigned.Encode(payload, (uint)sharedTable.Size);
            }
        }
        _sections.Write(module, 2, _snapshotReaderFactory(payloadBuffer).Read());
    }

    private void WriteMemoryImport(IWasmBinaryWriter payload, WasmModuleBuildRequest request, WasmTargetLayout target)
    {
        _utf8.Encode(payload, request.MemoryImportModule);
        _utf8.Encode(payload, request.MemoryImportName);
        // A wasm32 memory has a maximum, declared here so no host can give the module a larger one (flags 0x01); a
        // wasm64 memory has none (0x04).
        payload.Write([0x02, target.UsesMemory64 ? (byte)0x04 : (byte)0x01]);
        if (target.UsesMemory64)
        {
            _unsigned64.Encode(payload, 1);
        }
        else
        {
            _unsigned.Encode(payload, 1);
            _unsigned.Encode(payload, Wasm32MaximumPages);
        }
    }

    private void WriteMemorySection(IWasmBinaryWriter module, WasmModuleMemory memory, WasmTargetLayout target)
    {
        var payloadBuffer = new WasmBinaryBuffer();
        var payload = _writerFactory(payloadBuffer);
        payload.Write([0x01, target.UsesMemory64 ? (byte)0x04 : (byte)0x00]);
        _unsigned.Encode(payload, (uint)memory.Pages);
        _sections.Write(module, 5, _snapshotReaderFactory(payloadBuffer).Read());
    }

    private void WriteStackPointerSection(IWasmBinaryWriter module, int stackPointer, WasmTargetLayout target)
    {
        var payloadBuffer = new WasmBinaryBuffer();
        var payload = _writerFactory(payloadBuffer);
        // One mutable global of the target's address type.
        payload.Write([0x01, (byte)WasmValueTypes.FromCli(CliValueKind.NativeInt, target), 0x01]);
        WriteAddressExpression(payload, stackPointer, target);
        _sections.Write(module, 6, _snapshotReaderFactory(payloadBuffer).Read());
    }

    private void WriteStartSection(IWasmBinaryWriter module, int function)
    {
        var payloadBuffer = new WasmBinaryBuffer();
        _unsigned.Encode(_writerFactory(payloadBuffer), (uint)function);
        _sections.Write(module, 8, _snapshotReaderFactory(payloadBuffer).Read());
    }

    private void WriteTableSection(IWasmBinaryWriter module, WasmModuleTable table, WasmTargetLayout target)
    {
        var payloadBuffer = new WasmBinaryBuffer();
        var payload = _writerFactory(payloadBuffer);
        // One table of functions, which never grows. Its elements are numbered as the memory is, so a pointer needs no
        // conversion.
        payload.Write([0x01, 0x70, target.UsesMemory64 ? (byte)0x05 : (byte)0x01]);
        _unsigned.Encode(payload, (uint)table.Size);
        _unsigned.Encode(payload, (uint)table.Size);
        _sections.Write(module, 4, _snapshotReaderFactory(payloadBuffer).Read());
    }

    private void WriteElementSection(IWasmBinaryWriter module, ImmutableArray<int> functions, WasmTargetLayout target)
    {
        var payloadBuffer = new WasmBinaryBuffer();
        var payload = _writerFactory(payloadBuffer);
        // One segment, from element 1 of the table.
        payload.Write([0x01, 0x00]);
        WriteAddressExpression(payload, 1, target);
        _unsigned.Encode(payload, (uint)functions.Length);
        foreach (var function in functions) _unsigned.Encode(payload, (uint)function);
        _sections.Write(module, 9, _snapshotReaderFactory(payloadBuffer).Read());
    }

    private void WriteAddressExpression(IWasmBinaryWriter payload, int address, WasmTargetLayout target)
    {
        var instructions = _instructionWriterFactory(payload);
        instructions.Write(target.UsesMemory64
            ? WasmInstruction.WithOperand(WasmOpcodes.I64Constant, WasmInstructionOperand.Signed64(address))
            : WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(address)));
        instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private void WriteFunctionSection(
        IWasmBinaryWriter module,
        int[] typeIndices)
    {
        var payloadBuffer = new WasmBinaryBuffer();
        var payload = _writerFactory(payloadBuffer);
        _unsigned.Encode(payload, (uint)typeIndices.Length);
        foreach (var index in typeIndices)
        {
            _unsigned.Encode(payload, (uint)index);
        }
        _sections.Write(module, 3, _snapshotReaderFactory(payloadBuffer).Read());
    }

    private void WriteExportSection(
        IWasmBinaryWriter module,
        IReadOnlyList<WasmExport> exports)
    {
        var payloadBuffer = new WasmBinaryBuffer();
        var payload = _writerFactory(payloadBuffer);
        _unsigned.Encode(payload, (uint)exports.Count);
        foreach (var export in exports)
        {
            _utf8.Encode(payload, export.Name);
            payload.Write([(byte)export.Kind]);
            _unsigned.Encode(payload, (uint)export.Index);
        }
        _sections.Write(module, 7, _snapshotReaderFactory(payloadBuffer).Read());
    }

    private void WriteCodeSection(
        IWasmBinaryWriter module,
        IReadOnlyList<WasmFunctionDefinition> functions)
    {
        _functionLimits.Validate(functions);
        var payloadBuffer = new WasmBinaryBuffer();
        var payload = _writerFactory(payloadBuffer);
        _unsigned.Encode(payload, (uint)functions.Count);
        foreach (var function in functions)
        {
            _unsigned.Encode(payload, (uint)function.Body.Length);
            payload.Write(function.Body);
        }
        _sections.Write(module, 10, _snapshotReaderFactory(payloadBuffer).Read());
    }

    private void WriteDataSection(
        IWasmBinaryWriter module,
        IReadOnlyList<DataSegment> segments,
        WasmTargetLayout target)
    {
        var payloadBuffer = new WasmBinaryBuffer();
        var payload = _writerFactory(payloadBuffer);
        var coalesced = Coalesce(segments);
        _unsigned.Encode(payload, (uint)coalesced.Count);
        foreach (var segment in coalesced)
        {
            payload.Write([0x00]);
            WriteAddressExpression(payload, segment.Address, target);
            _unsigned.Encode(payload, (uint)segment.Data.Length);
            payload.Write(segment.Data.AsSpan());
        }
        _sections.Write(module, 11, _snapshotReaderFactory(payloadBuffer).Read());
    }

    // A segment that starts where the one before it ends joins it: the same bytes at the same addresses, written
    // in the same order, so the memory image does not change. One segment per string, descriptor and stack-trace
    // name would otherwise pass the 100,000 data segments that engines and validators accept.
    private static List<DataSegment> Coalesce(IReadOnlyList<DataSegment> segments)
    {
        var coalesced = new List<DataSegment>();
        var first = 0;
        while (first < segments.Count)
        {
            var start = segments[first];
            var end = (long)start.Address + start.Data.Length;
            var next = first + 1;
            while (next < segments.Count && segments[next].Address == end)
            {
                end += segments[next].Data.Length;
                next++;
            }

            if (next == first + 1)
            {
                coalesced.Add(start);
            }
            else
            {
                var data = ImmutableArray.CreateBuilder<byte>(checked((int)(end - start.Address)));
                for (var index = first; index < next; index++)
                {
                    data.AddRange(segments[index].Data);
                }
                coalesced.Add(new(start.Address, data.MoveToImmutable()));
            }
            first = next;
        }
        return coalesced;
    }

    private void WriteNameSection(
        IWasmBinaryWriter module,
        IReadOnlyList<WasmFunctionImport> imports,
        IReadOnlyList<WasmFunctionDefinition> functions)
    {
        var namesBuffer = new WasmBinaryBuffer();
        var names = _writerFactory(namesBuffer);
        _unsigned.Encode(names, (uint)(imports.Count + functions.Count));
        var index = 0;
        foreach (var import in imports)
        {
            _unsigned.Encode(names, (uint)index++);
            _utf8.Encode(names, $"{import.Module}.{import.Name}");
        }
        foreach (var function in functions)
        {
            _unsigned.Encode(names, (uint)index++);
            _utf8.Encode(names, function.Name);
        }

        var subsectionBuffer = new WasmBinaryBuffer();
        var subsection = _writerFactory(subsectionBuffer);
        subsection.Write([1]);
        _unsigned.Encode(subsection, (uint)namesBuffer.Length);
        subsection.Write(_snapshotReaderFactory(namesBuffer).Read());

        var payloadBuffer = new WasmBinaryBuffer();
        var payload = _writerFactory(payloadBuffer);
        _utf8.Encode(payload, "name");
        payload.Write(_snapshotReaderFactory(subsectionBuffer).Read());
        _sections.Write(module, 0, _snapshotReaderFactory(payloadBuffer).Read());
    }
}
