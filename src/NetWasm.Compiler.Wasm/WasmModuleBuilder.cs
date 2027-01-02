// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.ModuleEncoding;

namespace NetWasm.Compiler.Wasm;

public sealed record WasmFunctionType(
    ImmutableArray<CliValueKind> Parameters,
    CliValueKind Result)
{
    // The results after Result, for a function that returns several values (Result is then the first); empty for one
    // result or none.
    public ImmutableArray<CliValueKind> MoreResults { get; init; } = [];

    // Every result, in order; none for Void.
    public ImmutableArray<CliValueKind> Results => Result == CliValueKind.Void ? [] : [Result, .. MoreResults];

    // Whether the other type has the same parameters and results.
    public bool SameAs(WasmFunctionType other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Result == other.Result && Parameters.AsSpan().SequenceEqual(other.Parameters.AsSpan()) &&
            MoreResults.AsSpan().SequenceEqual(other.MoreResults.AsSpan());
    }

    public static WasmFunctionType Create(
        CliValueKind result,
        params CliValueKind[] parameters) =>
        new([.. parameters], result);
}

public sealed record WasmFunctionImport(
    string Module,
    string Name,
    WasmFunctionType Type);

public sealed record WasmFunctionDefinition(
    string Name,
    WasmFunctionType Type,
    byte[] Body)
{
    public bool IsAggressiveInlining { get; init; }
    public bool IsNoInlining { get; init; }

    // Whether the function writes memory that belongs to nothing, so the checked mode leaves its accesses unchecked.
    public bool ClearsUnusedMemory { get; init; }

    // The method definition the function compiles; null for a function the compiler generates.
    public EntityKey? Method { get; init; }

    // The call of the program as read each call of the body makes, in the body's order (CilInstruction.CallSite, 0 for
    // none); empty when no call names one.
    public ImmutableArray<long> CallSites { get; init; } = [];
}

public enum WasmExportKind : byte
{
    Function = 0,
    Memory = 2,
}

public sealed record WasmExport(
    string Name,
    int Index,
    WasmExportKind Kind = WasmExportKind.Function);

public sealed record WasmModuleBuildRequest(
    IReadOnlyList<WasmFunctionImport> FunctionImports,
    string MemoryImportModule,
    string MemoryImportName,
    IReadOnlyList<WasmFunctionDefinition> Functions,
    IReadOnlyList<WasmExport> Exports,
    IReadOnlyList<DataSegment> DataSegments,
    bool IncludeManagedExceptionTag,
    WasmTarget Target,
    bool IncludeNameSection = true)
{
    // The memory the module defines; null for a module that imports the one MemoryImportName names.
    public WasmModuleMemory? DefinedMemory { get; init; }

    // The table the module defines or shares; null for a module without one.
    public WasmModuleTable? Table { get; init; }

    // The types the code calls through a table by, where the module gets its table once it is written (FunctionSlotWriter): the
    // module's first types, as a table's CallTypes are.
    public ImmutableArray<WasmFunctionType> CallTypes { get; init; } = [];

    // Where the module's stack pointer and table come from when it shares the memory it imports with a module that defines
    // them; null for a module that defines what it has.
    public WasmSharedStorage? SharedStorage { get; init; }

    // The function an engine calls when it instantiates the module.
    public int? StartFunction { get; init; }
}

// The names another module exports its shadow stack's pointer and its function table by.
public sealed record WasmSharedStorage(string Module, string StackPointer, string Table);

// The functions called through a pointer. Element 0 is empty, so a null pointer traps, and element n + 1 holds Functions[n].
// CallTypes are the module's first types, so call_indirect names CallTypes[n] as type n.
public sealed record WasmModuleTable(ImmutableArray<WasmFunctionType> CallTypes, ImmutableArray<int> Functions)
{
    // The elements the module fills, with the empty one.
    public int Size => Functions.Length + 1;
}

// A memory of its own for a module, without a maximum. StackPointer is the starting value of the module's one global, the
// address its shadow stack grows down from; null for a module that keeps nothing there.
public sealed record WasmModuleMemory(int Pages, int? StackPointer = null);

public interface IWasmModuleBuilder
{
    byte[] Build(WasmModuleBuildRequest request);

    byte[] Build(
        IReadOnlyList<WasmFunctionImport> functionImports,
        string memoryImportModule,
        string memoryImportName,
        IReadOnlyList<WasmFunctionDefinition> functions,
        IReadOnlyList<WasmExport> exports,
        IReadOnlyList<DataSegment> dataSegments,
        bool includeManagedExceptionTag = false,
        WasmTarget target = WasmTarget.Wasm32,
        bool includeNameSection = true);
}

public sealed class WasmModuleBuilder : IWasmModuleBuilder
{
    private readonly IModuleEncoder _encoder;

    public WasmModuleBuilder(IModuleEncoder encoder)
    {
        ArgumentNullException.ThrowIfNull(encoder);
        _encoder = encoder;
    }

    public byte[] Build(WasmModuleBuildRequest request) => _encoder.Encode(request);

    public byte[] Build(
        IReadOnlyList<WasmFunctionImport> functionImports,
        string memoryImportModule,
        string memoryImportName,
        IReadOnlyList<WasmFunctionDefinition> functions,
        IReadOnlyList<WasmExport> exports,
        IReadOnlyList<DataSegment> dataSegments,
        bool includeManagedExceptionTag = false,
        WasmTarget target = WasmTarget.Wasm32,
        bool includeNameSection = true)
    {
        return _encoder.Encode(new WasmModuleBuildRequest(
            functionImports,
            memoryImportModule,
            memoryImportName,
            functions,
            exports,
            dataSegments,
            includeManagedExceptionTag,
            target,
            includeNameSection));
    }
}
