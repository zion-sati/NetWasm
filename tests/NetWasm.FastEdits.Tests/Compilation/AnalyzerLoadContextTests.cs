// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.CodeAnalysis.CSharp;
using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.Tests.Compilation;

public sealed class AnalyzerLoadContextTests
{
    [Fact]
    public void SharesTheCompilersOwnAssemblies()
    {
        using var folder = new TestFolder();
        var context = new AnalyzerLoadContext(folder.Root, TestFolder.CompilerFolder, new AnalyzerFileFinder([]));

        Assert.Same(typeof(CSharpCompilation).Assembly, context.LoadFromAssemblyName(typeof(CSharpCompilation).Assembly.GetName()));
    }
}
