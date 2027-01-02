// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.PortableExecutable;
using System.Runtime.CompilerServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Tests;

public sealed class MetadataMethodBodyBlockReaderTests
{
    [Fact]
    public void ReadReportsMethodsWithoutBodiesThroughItsInterface()
    {
        var ledger = new MethodCodeLedger();
        var reader = new MetadataMethodBodyBlockReader(new FixedSymbols(), ledger);
        var source = (PEReader)RuntimeHelpers.GetUninitializedObject(typeof(PEReader));

        var exception = Assert.Throws<CompilerException>(() =>
            ((IMetadataMethodBodyBlockReader)reader)
                .Read(source, MetadataActorTestData.Method));

        Assert.Equal(DiagnosticCode.InvalidCil, exception.Diagnostic.Code);
        Assert.Equal("Test.Namespace.Sample::Run", exception.Diagnostic.Method);
        Assert.Contains("method has no CIL body", exception.Message);
        Assert.Empty(ledger.Methods);
    }

    // Before it is read, so that one whose code is malformed counts too.
    [Fact]
    public void AMethodThatIsReadIsNotedOnce()
    {
        using var image = new PEReader(File.OpenRead(typeof(MetadataMethodBodyBlockReaderTests).Assembly.Location));
        var metadata = System.Reflection.Metadata.PEReaderExtensions.GetMetadataReader(image);
        var address = metadata.MethodDefinitions.Select(metadata.GetMethodDefinition).First(static method => method.RelativeVirtualAddress != 0).RelativeVirtualAddress;
        var method = MetadataActorTestData.Method with { RelativeVirtualAddress = address };
        var ledger = new MethodCodeLedger();
        var reader = new MetadataMethodBodyBlockReader(new FixedSymbols(), ledger);

        Assert.NotEmpty(reader.Read(image, method).GetILBytes()!);
        reader.Read(image, method);

        Assert.Equal([method.Key], ledger.Methods);
    }

    private sealed class FixedSymbols : ISymbolFormatter
    {
        public string Format(EntityKey key) => "Test.Namespace.Sample";

        public string Format(MethodDefinitionModel method) =>
            "Test.Namespace.Sample::Run";
    }
}
