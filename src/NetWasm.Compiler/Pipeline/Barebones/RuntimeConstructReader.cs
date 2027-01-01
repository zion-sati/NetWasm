// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.LibraryAllocations;

namespace NetWasm.Compiler.Pipeline.Barebones;

// A barebones program has no runtime, so it may use nothing a runtime or a NetWasm host answers, and only the native libraries it links.
internal sealed class RuntimeConstructReader(ICalledMethodResolverFactory calledMethods) : IBarebonesConstructReader
{
    private readonly ICalledMethodResolverFactory _calledMethods =
        calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));

    public IEnumerable<BarebonesConstruct> Read(CilMethodBody body, ProgramReachability program, CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(options);
        var linked = options.NativeArchives.Select(static archive => archive.Library).ToHashSet(StringComparer.Ordinal);
        var calls = _calledMethods.Create(program.Methods, program.MethodInstances, program.Symbols);
        foreach (var instruction in body.Instructions)
        {
            if (Describe(instruction, program, calls, linked) is { } description)
                yield return new(instruction.SourceOffset, description);
        }
    }

    private static string? Describe(CilInstruction instruction, ProgramReachability program, ICalledMethodResolver calls,
        HashSet<string> linked) =>
        instruction.Operation switch
        {
            CilOperation.MaterializeType => "typeof, which needs a Type object",
            CilOperation.Call or CilOperation.CallVirtual or CilOperation.LoadFunction when
                calls.Resolve(instruction)?.Definition is { } method => Describe(method, program, linked),
            _ => null,
        };

    private static string? Describe(MethodDefinitionModel method, ProgramReachability program, HashSet<string> linked)
    {
        if (UnsupportedLibraryMembers.Describe(program.Symbols.Format(method.DeclaringType), method.Name) is { } missing) return missing;
        if (method.NativeImport is { HasWasmImportLinkage: false } import &&
            import.LibraryName != AllocatorLibrary.Name && !linked.Contains(import.LibraryName))
        {
            return $"a call of {program.Symbols.Format(method)}, which [DllImport] takes from the native library " +
                $"'{import.LibraryName}', and the program links no library of that name: add its archive as a NativeLibrary item, " +
                $"or add [WasmImportLinkage] to import the function from the module '{import.LibraryName}'";
        }
        if (method.JSImport is not null || method.WitImport is not null)
        {
            return $"a call of {program.Symbols.Format(method)}, which a NetWasm host answers: " +
                "import it with [DllImport] and [WasmImportLinkage]";
        }
        return null;
    }
}
