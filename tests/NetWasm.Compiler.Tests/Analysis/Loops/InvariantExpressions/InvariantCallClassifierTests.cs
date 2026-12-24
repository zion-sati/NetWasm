// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantExpressions;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis;
using static NetWasm.Compiler.Tests.Analysis.Loops.InvariantExpressions.ExpressionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantExpressions;

public sealed class InvariantCallClassifierTests
{
    private static readonly MethodInstanceModel Any = Method("Math", "Any", Real, [Real]);

    [Fact]
    public void AcceptsAPureMathFunctionAndAVectorReinterpretation()
    {
        Assert.True(IsInvariant(Any, pure: true));
        Assert.True(IsInvariant(Any, intrinsic: RuntimeIntrinsic.SimdReinterpret));
        Assert.False(IsInvariant(Any));
        Assert.False(IsInvariant(Any, intrinsic: RuntimeIntrinsic.UnsafeAdd));
    }

    // A vector element is read at a constant lane inside its 16-byte vector.
    [Theory]
    [InlineData("i1", 15, true)]
    [InlineData("u1", 16, false)]
    [InlineData("i2", 7, true)]
    [InlineData("u2", 8, false)]
    [InlineData("char", 7, true)]
    [InlineData("i4", 3, true)]
    [InlineData("u4", 4, false)]
    [InlineData("f4", -1, false)]
    [InlineData("i8", 1, true)]
    [InlineData("u8", 2, false)]
    [InlineData("f8", 1, true)]
    [InlineData("nint", 0, false)]
    public void AcceptsAnElementAtAConstantLaneInsideTheVector(string element, int lane, bool inside)
    {
        var type = CliTypeIdentity.Primitive(element, CliValueKind.I4);
        var ofVector = Method("Vector128", "GetElement", type, [Integer, Integer], arguments: [type]);
        var ofType = Method("Vector128`1", "GetElement", type, [Integer], isStatic: false, typeArguments: [type]);

        Assert.Equal(inside, IsInvariant(ofVector, intrinsic: RuntimeIntrinsic.SimdGetElement, lane: lane));
        Assert.Equal(inside, IsInvariant(ofType, intrinsic: RuntimeIntrinsic.SimdGetElement, lane: lane));
    }

    [Theory]
    [InlineData("no constant")]
    [InlineData("first in the run")]
    [InlineData("no element type")]
    public void RefusesAnElementItCannotPlace(string shape)
    {
        var type = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var method = Method("Vector128", "GetElement", type, [Integer, Integer], arguments: shape == "no element type" ? [] : [type]);
        var code = Numbered(shape == "no constant" ? I(CilOperation.LoadArgument, 0) : I(CilOperation.LoadInt32, 0), Call(method));

        Assert.False(new InvariantCallClassifier(new Intrinsics(RuntimeIntrinsic.SimdGetElement), new Pure(false))
            .IsInvariant(code, shape == "first in the run" ? 1 : 0, 1, method));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new InvariantCallClassifier(null!, new Pure(false)));
        Assert.Throws<ArgumentNullException>(() => new InvariantCallClassifier(new Intrinsics(null), null!));
    }

    private static bool IsInvariant(MethodInstanceModel method, bool pure = false, RuntimeIntrinsic? intrinsic = null, int lane = 0)
    {
        var code = Numbered(I(CilOperation.LoadInt32, lane), Call(method));
        return new InvariantCallClassifier(new Intrinsics(intrinsic), new Pure(pure)).IsInvariant(code, 0, 1, method);
    }

    private sealed class Intrinsics(RuntimeIntrinsic? value) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = value.GetValueOrDefault();
            return value is not null;
        }
    }

    private sealed class Pure(bool pure) : IPureMathCallClassifier
    {
        public bool IsPure(MethodInstanceModel method) => pure;
    }
}
