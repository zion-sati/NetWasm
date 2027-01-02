// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Warnings;

// Once for each reached P/Invoke whose library the program does not link: it compiles to a body that throws
// DllNotFoundException (NativeLibraryBinding), so a call that runs fails as Mono's WebAssembly build fails one.
internal sealed class UnlinkedNativeImportFinder : IProgramWarningFinder
{
    public IEnumerable<ProgramWarning> Find(ReachableProgram program, ISymbolFormatter symbols, CompilationPreparation preparation)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(preparation);
        return program.Methods.Values
            .Select(static body => body.Method.Definition)
            .Where(static method => method.UnboundNativeImport is not null)
            .DistinctBy(static method => method.Key)
            .Select(method => (Name: symbols.Format(method), Import: method.UnboundNativeImport!))
            .OrderBy(static method => method.Name, StringComparer.Ordinal)
            .Select(static method => new ProgramWarning(DiagnosticCode.UnlinkedNativeLibrary, method.Name,
                $"{method.Name} imports '{method.Import.EntryPoint}' from native library '{method.Import.LibraryName}', which the application " +
                "does not link; calling it throws DllNotFoundException. Reference the package or NativeLibrary item that provides it, " +
                "or keep the call unreached."));
    }
}
