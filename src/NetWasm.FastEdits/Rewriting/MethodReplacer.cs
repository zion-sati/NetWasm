// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.IO;
using System.Runtime.InteropServices;
using Mono.Cecil;
using Mono.Cecil.Cil;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Outlines;

namespace NetWasm.FastEdits.Rewriting;

/// <summary>
/// Always starts from the step's own output and never from an edit before, so no edit can leave anything behind for the next.
/// </summary>
internal sealed class MethodReplacer : IMethodReplacer
{
    public EmittedAssembly Replace(RewrittenAssembly last, EmittedAssembly source, AssemblyOutline outline, FrozenSet<string> changed, FrozenSet<string> moved)
    {
        ArgumentNullException.ThrowIfNull(last);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(outline);
        ArgumentNullException.ThrowIfNull(changed);
        ArgumentNullException.ThrowIfNull(moved);
        using var from = Read(source);
        using var into = Read(last.Result);
        var bodies = new MethodBodyCopier(new ReferenceMapper(into, outline.Tokens, last.Tokens));
        foreach (var name in changed) bodies.Copy(Find(from, outline.Tokens[name]), Find(into, last.Tokens[name]));
        foreach (var name in moved) MethodLineCopier.Copy(Find(from, outline.Tokens[name]), Find(into, last.Tokens[name]), last.Rewritten.Contains(name));
        // The step passes on the id of what the C# compiler wrote, and Cecil that of the file it read. Whoever knows an assembly by
        // its id would take this one for the last build's.
        into.Mvid = from.Mvid;
        using var assembly = new MemoryStream();
        using var symbols = new MemoryStream();
        into.Write(assembly, new WriterParameters { WriteSymbols = true, SymbolStream = symbols, SymbolWriterProvider = new PortablePdbWriterProvider() });
        return new([.. assembly.ToArray()], [.. symbols.ToArray()], source.Diagnostics);
    }

    private static MethodDefinition Find(ModuleDefinition module, int token) => (MethodDefinition)module.LookupToken(token);

    private static ModuleDefinition Read(EmittedAssembly assembly) => ModuleDefinition.ReadModule(Open(assembly.Assembly), new ReaderParameters(ReadingMode.Deferred)
    {
        InMemory = true,
        ReadSymbols = true,
        SymbolReaderProvider = new PortablePdbReaderProvider(),
        SymbolStream = Open(assembly.Symbols),
    });

    private static MemoryStream Open(System.Collections.Immutable.ImmutableArray<byte> content) => new(ImmutableCollectionsMarshal.AsArray(content)!, writable: false);
}
