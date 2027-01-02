// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.LibraryAllocations;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Pipeline.Barebones;

// One allocator serves the program and its libraries, so that either frees what the other allocated: the program's own, else that of
// a library it links, else the default. The default leaves the link where another serves, or its calloc would answer for the other's.
internal sealed class AllocatorSelector(INativeArchiveFunctionTypeReader functions) : IAllocatorSelector
{
    private readonly INativeArchiveFunctionTypeReader _functions = functions ?? throw new ArgumentNullException(nameof(functions));

    public ImmutableArray<(string Library, string Path)> Select(
        ImmutableArray<(string Library, string Path)> archives, ImmutableHashSet<string> programFunctions)
    {
        ArgumentNullException.ThrowIfNull(programFunctions);
        var others = archives.Where(static archive => archive.Library != AllocatorLibrary.Name).ToImmutableArray();
        var definers = others.Select(static archive => archive.Path).Distinct(StringComparer.Ordinal)
            .Select(path => (Path: path, Functions: Defined(_functions.Read(path).Keys)))
            .Where(static archive => !archive.Functions.IsEmpty)
            .ToImmutableArray();
        var own = Defined(programFunctions);
        if (own.IsEmpty && definers.IsEmpty) return archives;
        if (!own.IsEmpty && !definers.IsEmpty)
            throw Invalid($"the program and its native library '{definers[0].Path}' both define '{AllocatorLibrary.Allocate}' or " +
                $"'{AllocatorLibrary.Free}', and one of them has to serve both");
        if (own.Union(definers.SelectMany(static archive => archive.Functions)) is { Count: 1 } only)
            throw Invalid($"the program or its native libraries define '{only.Single()}' alone: define both " +
                $"'{AllocatorLibrary.Allocate}' and '{AllocatorLibrary.Free}', or neither to use NetWasm's");
        return others.AddRange(definers.Select(static archive => (AllocatorLibrary.Name, archive.Path)));
    }

    private static ImmutableHashSet<string> Defined(IEnumerable<string> functions) =>
        functions.Where(static name => name is AllocatorLibrary.Allocate or AllocatorLibrary.Free).ToImmutableHashSet(StringComparer.Ordinal);

    private static CompilerException Invalid(string problem) => new(new CompilerDiagnostic(DiagnosticCode.NativeInterop, problem));
}
