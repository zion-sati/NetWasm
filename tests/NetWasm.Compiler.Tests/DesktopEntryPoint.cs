// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace NetWasm.Compiler.Tests;

/// <summary>Runs <c>EntryPoint.Run</c> of a source on the .NET that runs the tests.</summary>
internal static class DesktopEntryPoint
{
    internal static int Run(string source, int value)
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Select(static path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("DesktopEntryPoint", [CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = new MemoryStream();
        var emitted = compilation.Emit(stream, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics));
        stream.Position = 0;
        var context = new AssemblyLoadContext("DesktopEntryPoint", isCollectible: true);
        try
        {
            return (int)context.LoadFromStream(stream).GetType("EntryPoint")!.GetMethod("Run")!.Invoke(null, [value])!;
        }
        finally
        {
            context.Unload();
        }
    }
}
