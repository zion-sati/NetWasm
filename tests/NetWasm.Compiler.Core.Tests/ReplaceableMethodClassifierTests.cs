// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.Core.Tests;

// The methods a patch may give another body: those of the assemblies a hot-reload build names.
public sealed class ReplaceableMethodClassifierTests
{
    [Theory]
    [InlineData("App", true)]
    [InlineData("Lib", true)]
    [InlineData("System.Private.CoreLib", false)]
    public void TheNamedAssembliesMethodsAreReplaceable(string assembly, bool replaceable) =>
        Assert.Equal(replaceable, new AssemblyMethodClassifier(new HashSet<string> { "App", "Lib" }).IsReplaceable(Method(assembly)));

    [Fact]
    public void AnyOtherBuildReplacesNone() => Assert.False(new NoReplaceableMethods().IsReplaceable(Method("App")));

    [Fact]
    public void RejectsWhatItNeedsAndIsNotGiven()
    {
        Assert.Throws<ArgumentNullException>("assemblies", () => new AssemblyMethodClassifier(null!));
        Assert.Throws<ArgumentNullException>("method", () => new AssemblyMethodClassifier(new HashSet<string>()).IsReplaceable(null!));
        Assert.Throws<ArgumentNullException>("method", () => new NoReplaceableMethods().IsReplaceable(null!));
    }

    private static MethodDefinitionModel Method(string assembly) =>
        new(new(new(assembly), 0x06000001), new(new(assembly), 0x02000001), "Run", true, new(CliValueKind.Void, []), 0);
}
