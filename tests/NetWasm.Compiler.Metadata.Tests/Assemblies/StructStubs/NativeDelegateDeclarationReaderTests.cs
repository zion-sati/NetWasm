// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using NetWasm.Compiler.Metadata.Assemblies.StructStubs;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.StructStubs;

public sealed class NativeDelegateDeclarationReaderTests
{
    private static readonly NativeDelegateDeclarationReader Reader = new(CompiledAssembly.Attributes, new NativeParameterFactsReader());

    // [UnmanagedFunctionPointer] says what DllImport's fields say on an import; without it a delegate has their defaults.
    [Theory]
    [InlineData("", MethodImportAttributes.CallingConventionWinApi, null)]
    [InlineData("[UnmanagedFunctionPointer(CallingConvention.Winapi)]", MethodImportAttributes.CallingConventionWinApi, null)]
    [InlineData("[UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]",
        MethodImportAttributes.CallingConventionWinApi | MethodImportAttributes.CharSetUnicode, null)]
    [InlineData("[UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Auto, SetLastError = true)]",
        MethodImportAttributes.CallingConventionWinApi | MethodImportAttributes.CharSetAuto | MethodImportAttributes.SetLastError, null)]
    [InlineData("[UnmanagedFunctionPointer(CallingConvention.ThisCall, CharSet = CharSet.Ansi, SetLastError = false, BestFitMapping = true)]",
        MethodImportAttributes.CallingConventionWinApi, null)]
    [InlineData("[UnmanagedFunctionPointer(CallingConvention.FastCall)]", MethodImportAttributes.CallingConventionWinApi,
        "calling convention 'FastCall' is not supported")]
    public void ReadsTheTypesAttribute(string attribute, MethodImportAttributes expected, string? unsupported)
    {
        using var assembly = CompiledAssembly.Of($"using System.Runtime.InteropServices; {attribute} public delegate int Callee([Out] int[] a, int b);");

        var declaration = Reader.Read(assembly.Reader, assembly.Reader.GetMethodDefinition(assembly.Method("Invoke")), 2);

        Assert.Equal(expected, declaration.Attributes);
        Assert.Equal(unsupported, declaration.UnsupportedCallingConvention);
        Assert.False(declaration.IsVarArg);
        Assert.Equal(new NativeParameterFactsReader().Read(assembly.Reader, assembly.Reader.GetMethodDefinition(assembly.Method("Invoke")), 2).Flows,
            declaration.ParameterFlows);
    }

    [Fact]
    public void ItsMetadataIsRequired() =>
        Assert.Throws<ArgumentNullException>("metadata", () => Reader.Read(null!, default, 0));
}
