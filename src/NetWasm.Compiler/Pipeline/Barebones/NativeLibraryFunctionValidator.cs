// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Wasm;

namespace NetWasm.Compiler.Pipeline.Barebones;

// The linker goes by a function's name alone, so it would take one from another library, or one with other parameters.
internal sealed class NativeLibraryFunctionValidator(INativeArchiveFunctionTypeReader archives) : INativeLibraryFunctionValidator
{
    private readonly INativeArchiveFunctionTypeReader _archives = archives ?? throw new ArgumentNullException(nameof(archives));

    public void Validate(
        ImmutableArray<WasmNativeImport> functions, ImmutableArray<(string Library, string Path)> archives, WasmTarget target)
    {
        var used = functions.Select(static function => function.LibraryName).ToHashSet(StringComparer.Ordinal);
        var libraries = archives.Where(archive => used.Contains(archive.Library))
            .ToLookup(static archive => archive.Library, archive => _archives.Read(archive.Path), StringComparer.Ordinal);
        var problems = functions.Select(function => Problem(function, libraries[function.LibraryName], target))
            .OfType<string>().ToArray();
        if (problems.Length != 0)
            throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.NativeInterop, string.Join("; ", problems)));
    }

    private static string? Problem(
        WasmNativeImport function, IEnumerable<ImmutableDictionary<string, NativeFunctionType>> archives, WasmTarget target)
    {
        var type = archives.Select(functions => functions.GetValueOrDefault(function.EntryPoint))
            .FirstOrDefault(static found => found is not null);
        if (type is null)
            return $"the native library '{function.LibraryName}' does not define '{function.EntryPoint}'";
        // An archive of bitcode names only the fixed parameters of a variadic function.
        if (type.Variadic == true) return null;
        var declared = Describe(function.Parameters.Select(Name), function.ReturnType is { } result ? Name(result) : null);
        var defined = Describe(type.Parameters.Select(kind => Name(kind, target)),
            type.Result == CliValueKind.Void ? null : Name(type.Result, target));
        return declared == defined
            ? null
            : $"'{function.EntryPoint}' is declared as {declared}, and the native library '{function.LibraryName}' defines it as {defined}";
    }

    private static string Describe(IEnumerable<string> parameters, string? result) =>
        $"({string.Join(", ", parameters)}) -> {result ?? "nothing"}";

    private static string Name(CliValueKind kind, WasmTarget target) =>
        Name(WasmValueTypes.FromCli(kind, WasmTargetLayout.For(target)));

    private static string Name(WasmValueType type) => type.ToString().ToLowerInvariant();
}
