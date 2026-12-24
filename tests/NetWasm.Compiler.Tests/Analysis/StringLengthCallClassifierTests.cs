// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class StringLengthCallClassifierTests
{
    private static readonly AssemblyIdentity Fixture = new("StringLengths");
    private static readonly CliTypeIdentity String = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Other = CliTypeIdentity.Named(Fixture, "Fixture", "Other", false);

    [Theory]
    [InlineData(CilOperation.Call, true)]
    [InlineData(CilOperation.CallVirtual, true)]
    [InlineData(CilOperation.NewObject, false)]
    public void OnlyACallReadsALength(CilOperation operation, bool expected) =>
        Assert.Equal(expected, Classify(operation, Method("get_Length", String)));

    [Fact]
    public void AnotherMethodAStaticOneAnotherTypesOrNoMethodReadsNone()
    {
        Assert.False(Classify(CilOperation.Call, Method("GetHashCode", String)));
        Assert.False(Classify(CilOperation.Call, Method("get_Length", String, isStatic: true)));
        Assert.False(Classify(CilOperation.Call, Method("get_Length", Other)));
        Assert.False(Classify(CilOperation.Call, null));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new StringLengthCallClassifier(null!));
        Assert.Throws<ArgumentNullException>(() => new StringLengthCallClassifier(new Calls(null)).Classify(null!));
    }

    private static bool Classify(CilOperation operation, MethodInstanceModel? callee) =>
        new StringLengthCallClassifier(new Calls(callee)).Classify(new(0, 1, operation, new CilOperand.None()));

    private static MethodInstanceModel Method(string name, CliTypeIdentity owner, bool isStatic = false)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4);
        return new(new(new(Fixture, 0x06000001), new(Fixture, 0x02000001), name, isStatic, signature, 1), owner, [], signature);
    }

    private sealed class Calls(MethodInstanceModel? callee) : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => callee;
    }
}
