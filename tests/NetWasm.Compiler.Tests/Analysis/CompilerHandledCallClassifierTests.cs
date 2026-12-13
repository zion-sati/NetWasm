// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using static NetWasm.Compiler.Tests.Analysis.KnownArguments.KnownArgumentTestKit;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class CompilerHandledCallClassifierTests
{
    private static readonly CliTypeIdentity RuntimeTypeTable = CliTypeIdentity.Named(Assembly, "System", "RuntimeTypeTable", false);
    private static readonly CliTypeIdentity AttributeType = CliTypeIdentity.Named(Assembly, "System", "Attribute", false);

    [Theory]
    [InlineData("Intrinsic", true)]
    [InlineData("JSImport", true)]
    [InlineData("WitImport", true)]
    [InlineData("NativeImport", true)]
    [InlineData("Marker", true)]
    [InlineData("Query", true)]
    // [Intrinsic] alone is the JIT's hint: the method keeps its managed body.
    [InlineData("IntrinsicAttribute", false)]
    [InlineData("Plain", false)]
    public void TheCompilerHandlesCallsToPlaceholders(string fact, bool handled)
    {
        var method = fact switch
        {
            "Intrinsic" => Method("Registered", IntrinsicToken, 0),
            "JSImport" => Method("Imported", 1, 0, facts: static definition => definition with { JSImport = new("run", "tests") }),
            "WitImport" => Method("Imported", 1, 0, facts: static definition => definition with { WitImport = new("tests", "run") }),
            "NativeImport" => Method("Imported", 1, 0, facts: static definition => definition with
            {
                NativeImport = new NativeImportDeclaration("library", "run", default, false, false, null),
            }),
            "Marker" => Method("Interfaces", 1, 0, declaringType: RuntimeTypeTable),
            "Query" => Method("IsDefined", 1, 0, declaringType: AttributeType),
            "IntrinsicAttribute" => Method("Hinted", 1, 0, facts: static definition => definition with { IsIntrinsic = true }),
            _ => Method("Plain", 1, 0),
        };

        Assert.Equal(handled, new CompilerHandledCallClassifier(new Intrinsics()).Handles(method));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new CompilerHandledCallClassifier(null!));
        Assert.Throws<ArgumentNullException>(() => new CompilerHandledCallClassifier(new Intrinsics()).Handles(null!));
    }
}
