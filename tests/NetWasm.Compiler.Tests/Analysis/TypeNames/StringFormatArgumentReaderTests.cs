// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.TypeNames;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.TypeNames;

using static ClosedTypeShapes;

public sealed class StringFormatArgumentReaderTests
{
    private static readonly CliTypeIdentity Argument = Type(isValueType: false);

    [Fact]
    public void ReadsTheTypesACallOfTheFormatterIsMadeWith() =>
        Assert.Equal([Argument], Read(CilOperation.Call, Method("Format"), "System.Text.StringCompositeFormat"));

    [Fact]
    public void AnotherMethodOrInstructionHasNone()
    {
        Assert.Null(Read(CilOperation.Call, Method("Text"), "System.Text.StringCompositeFormat"));
        Assert.Null(Read(CilOperation.Call, Method("Format"), "System.String"));
        Assert.Null(Read(CilOperation.LoadFunction, Method("Format"), "System.Text.StringCompositeFormat"));
        Assert.Null(Read(CilOperation.Call, null, "System.Text.StringCompositeFormat"));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new StringFormatArgumentReader(null!, new Symbols("")));
        Assert.Throws<ArgumentNullException>(() => new StringFormatArgumentReader(new ClosedTypeFixedMethods(null), null!));
        Assert.Throws<ArgumentNullException>(
            () => new StringFormatArgumentReader(new ClosedTypeFixedMethods(null), new Symbols("")).Read(null!));
    }

    private static MethodInstanceModel Method(string name) => Getter(name) with { MethodArguments = [Argument] };

    private static IEnumerable<CliTypeIdentity>? Read(CilOperation operation, MethodInstanceModel? target, string declaringType) =>
        new StringFormatArgumentReader(new ClosedTypeFixedMethods(target), new Symbols(declaringType))
            .Read(new(0, 1, operation, new CilOperand.None()));

    private sealed class Symbols(string type) : ISymbolFormatter
    {
        public string Format(EntityKey key) => type;

        public string Format(MethodDefinitionModel method) => method.Name;
    }
}
