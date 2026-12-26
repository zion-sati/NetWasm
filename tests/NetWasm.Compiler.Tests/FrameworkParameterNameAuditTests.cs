// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Every public parameter of NetWasm's CoreLib and NetWasm.App has the name it has in .NET 11.0.0.
public sealed class FrameworkParameterNameAuditTests
{
    [Fact]
    public void NetWasmParametersHaveDotNetsNames()
    {
        var root = TestAssets.FindRepositoryRoot();
        var coreLib = Path.Combine(root, "src", "NetWasm.CoreLib", "bin", "Release", "net10.0", "NetWasm.CoreLib.dll");
        var differences = FrameworkParameterNameAudit.Compute(
            [coreLib, .. TestAssets.FrameworkAssemblies(root)],
            Directory.EnumerateFiles(UpstreamReferencePack.Directory(), "*.dll"));

        Assert.True(differences.Count == 0, "Parameters with other names than in .NET:\n" + string.Join('\n', differences));
    }

    [Fact]
    public void ReportsOnlyVisibleMethodsThatBothDefine()
    {
        const string ours = """
            public class A
            {
                public void Same(int x) { }
                public void Other<T>(T a, ref int[] b) { }
                protected void Inherited(string a) { }
                private void Hidden(int a) { }
                public void Extra(int a) { }
                public class Nested { public Nested(int a) { } }
                private class Closed { public void M(int a) { } }
            }
            """;
        var directory = Directory.CreateTempSubdirectory("netwasm-parameter-audit-");
        try
        {
            Assert.Equal(
            [
                "A+Nested..ctor(System.Int32) : System.Void\t(a) upstream (z)",
                "A.Inherited(System.String) : System.Void\t(a) upstream (z)",
                "A.Other`1(!!0, System.Int32[]&) : System.Void\t(a, b) upstream (z, b)",
            ], FrameworkParameterNameAudit.Compute(
                [Compile(directory.FullName, "Ours", ours)],
                [Compile(directory.FullName, "Upstream", ours.Replace("Extra", "Missing").Replace(" a)", " z)").Replace(" a,", " z,"))]));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static string Compile(string directory, string name, string source)
    {
        var path = Path.Combine(directory, name + ".dll");
        var result = CSharpCompilation.Create(name, [CSharpSyntaxTree.ParseText(source)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)], new(OutputKind.DynamicallyLinkedLibrary)).Emit(path);
        Assert.True(result.Success, string.Join('\n', result.Diagnostics));
        return path;
    }
}
