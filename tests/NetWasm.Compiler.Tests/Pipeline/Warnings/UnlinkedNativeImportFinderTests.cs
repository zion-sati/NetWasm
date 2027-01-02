// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Pipeline.Warnings;

namespace NetWasm.Compiler.Tests.Pipeline.Warnings;

public sealed class UnlinkedNativeImportFinderTests
{
    private static readonly ISymbolFormatter Symbols = new Names();

    // Two imports nothing links, and a method that imports nothing.
    private static ReachableProgram Marked() => ReportedPrograms.Of(
        ReportedPrograms.Method(2) with { UnboundNativeImport = Import("sound", "play") },
        ReportedPrograms.Method(1) with { UnboundNativeImport = Import("image", "decode") },
        ReportedPrograms.Method(0));

    [Fact]
    public void WarnsForEachImportNoLibraryProvidesInNameOrder()
    {
        var warnings = ProgramWarningFinders.Find(new UnlinkedNativeImportFinder(), Marked(), Symbols);

        Assert.Collection(warnings.Select(static warning => warning.Text),
            message => Assert.StartsWith("Run1 imports 'decode' from native library 'image', which the application does " +
                "not link; calling it throws DllNotFoundException.", message),
            message => Assert.StartsWith("Run2 imports 'play' from native library 'sound', which the application does " +
                "not link; calling it throws DllNotFoundException.", message));
    }

    private static NativeImportDeclaration Import(string library, string entryPoint) =>
        new(library, entryPoint, MethodImportAttributes.None, false, false, null);

    private sealed class Names : ISymbolFormatter
    {
        public string Format(EntityKey key) => throw new NotSupportedException();

        public string Format(MethodDefinitionModel method) => method.Name;
    }
}
