// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Tests;

// A call follows the struct convention where it runs a method's own function: the called method's, or, for an abstract method,
// that of the one its receiver has.
public sealed class StructConventionCallClassifierTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");

    [Theory]
    [InlineData(1, false, false, true)]
    [InlineData(0, true, false, true)]
    [InlineData(0, false, false, false)]
    [InlineData(1, false, true, false)]
    [InlineData(0, true, true, false)]
    public void ACallRunsABodyOrAnImplementation(int address, bool isAbstract, bool isIntrinsic, bool expected)
    {
        var signature = MethodSignatureModel.Create(CliTypeIdentity.Primitive("i4", CliValueKind.I4));
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Get", false, signature, address)
        {
            IsAbstract = isAbstract,
            IsVirtual = isAbstract,
        };
        var method = new MethodInstanceModel(definition, CliTypeIdentity.Named(Assembly, "Fixture", "IStore", false), [], signature);

        Assert.Equal(expected, new StructConventionCallClassifier(new Intrinsics(isIntrinsic)).CallsBody(method));
    }

    [Fact]
    public void ItNeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new StructConventionCallClassifier(null!));
        Assert.Throws<ArgumentNullException>(() => new StructConventionCallClassifier(new Intrinsics(false)).CallsBody(null!));
    }

    private sealed class Intrinsics(bool found) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return found;
        }
    }
}
