// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeNames;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.TypeNames;

using static ClosedTypeShapes;

public sealed class TypeNameCallReaderTests
{
    private static readonly CilInstruction Call = new(2, 3, CilOperation.CallVirtual, new CilOperand.None());

    [Theory]
    [InlineData("System.Reflection.MemberInfo", "get_Name", nameof(TypeNameKind.Name))]
    [InlineData("System.Type", "get_Name", nameof(TypeNameKind.Name))]
    [InlineData("System.Type", "get_FullName", nameof(TypeNameKind.FullName))]
    [InlineData("System.Object", "ToString", nameof(TypeNameKind.DisplayName))]
    [InlineData("System.Type", "ToString", nameof(TypeNameKind.DisplayName))]
    [InlineData("System.Type", "get_Namespace", null)]
    [InlineData("System.Object", "get_Name", null)]
    [InlineData("Fixtures.Other", "ToString", null)]
    public void ReadsTheNameAMemberOfTypeReturns(string declaringType, string method, string? expected) =>
        Assert.Equal(expected, Read(Getter(method), declaringType)?.ToString());

    [Fact]
    public void AStaticMethodAParameterOrAnUnresolvedCallIsNoNameRead()
    {
        var name = Getter("get_Name");

        Assert.Null(Read(name with { Definition = name.Definition with { IsStatic = true } }, "System.Type"));
        Assert.Null(Read(name with { Signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4) }, "System.Type"));
        Assert.Null(Read(null, "System.Type"));
    }

    [Fact]
    public void RejectsMissingDependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new TypeNameCallReader(null!, new Symbols("")));
        Assert.Throws<ArgumentNullException>(() => new TypeNameCallReader(new ClosedTypeFixedMethods(null), null!));
    }

    private static TypeNameKind? Read(MethodInstanceModel? target, string declaringType) =>
        new TypeNameCallReader(new ClosedTypeFixedMethods(target), new Symbols(declaringType)).Read(Call);

    private sealed class Symbols(string type) : ISymbolFormatter
    {
        public string Format(EntityKey key) => type;

        public string Format(MethodDefinitionModel method) => method.Name;
    }
}
