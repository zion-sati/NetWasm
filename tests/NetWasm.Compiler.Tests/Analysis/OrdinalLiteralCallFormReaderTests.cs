// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.OrdinalLiteralFixtures;

namespace NetWasm.Compiler.Tests.Analysis;

// Which of string's comparisons a call is, and what it takes: the comparison with the literal on either side, whether a
// StringComparison precedes the call and whether the result is negated.
public sealed class OrdinalLiteralCallFormReaderTests
{
    [Fact]
    public void ConstructorRejectsAMissingResolver() =>
        Assert.Throws<ArgumentNullException>(() => new OrdinalLiteralCallFormReader(null!));

    // The form as right, left, ordinal and negated; none for a call that is no comparison to take.
    [Theory]
    [InlineData("op_Equality", true, 2, false, "0,0,False,False")]
    [InlineData("op_Inequality", true, 2, false, "0,0,False,True")]
    [InlineData("Equals", true, 2, false, "0,0,False,False")]
    [InlineData("Equals", true, 2, true, "0,0,True,False")]
    [InlineData("Equals", false, 1, false, "1,0,False,False")]
    [InlineData("Equals", false, 1, true, "1,0,True,False")]
    [InlineData("StartsWith", false, 1, true, "2,,True,False")]
    [InlineData("EndsWith", false, 1, true, "3,,True,False")]
    [InlineData("StartsWith", false, 1, false, "none")]
    [InlineData("EndsWith", false, 1, false, "none")]
    [InlineData("Trim", false, 1, false, "none")]
    [InlineData("op_Equality", true, 1, false, "none")]
    [InlineData("Equals", false, 2, false, "none")]
    [InlineData("op_Inequality", false, 1, false, "none")]
    public void ACallIsReadByItsNameAndShape(string name, bool isStatic, int strings, bool ordinalArgument, string expected)
    {
        var parameters = Enumerable.Repeat(StringType, strings).Concat(ordinalArgument ? new[] { ComparisonType } : []).ToArray();

        var form = Reader().Read(Call(Method(name, isStatic, parameters)));

        Assert.Equal(expected, form is null ? "none" : $"{form.Right},{form.Left},{form.Ordinal},{form.Negated}");
    }

    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual)]
    public void ACallAndAVirtualCallAreBothRead(CilOperation operation)
    {
        var form = Reader().Read(Op(operation, new CilOperand.MethodInstance(Method("Equals", false, [StringType]))));

        Assert.NotNull(form);
    }

    [Fact]
    public void AnInstructionThatIsNoCallIsNotAskedAbout()
    {
        var calls = new Calls();

        Assert.Null(new OrdinalLiteralCallFormReader(calls).Read(Op(CilOperation.Nop)));
        Assert.Equal(0, calls.Asked);
    }

    [Fact]
    public void ACallTheResolverCannotResolveIsNotAComparison() =>
        Assert.Null(Reader().Read(Op(CilOperation.Call, new CilOperand.Entity(new(FrameworkAssembly, 0x0A000001)))));

    [Fact]
    public void AMethodOfAnotherTypeIsNotAComparison() =>
        Assert.Null(Reader().Read(Call(Method("Equals", false, [StringType], declaring: OtherType))));

    [Fact]
    public void AMethodWithoutParametersIsNotAComparison() =>
        Assert.Null(Reader().Read(Call(Method("Equals", false, []))));

    [Fact]
    public void AMethodThatReturnsNothingBoolIsNotAComparison() =>
        Assert.Null(Reader().Read(Call(Method("Equals", false, [StringType], returns: IntType))));

    [Fact]
    public void AMethodWithANonStringArgumentIsNotAComparison() =>
        Assert.Null(Reader().Read(Call(Method("Equals", true, [StringType, IntType]))));

    private static OrdinalLiteralCallFormReader Reader() => new(new Calls());

    private sealed class Calls : ICalledMethodResolver
    {
        public int Asked { get; private set; }

        public MethodInstanceModel? Resolve(CilInstruction instruction)
        {
            Asked++;
            return instruction.Operand is CilOperand.MethodInstance { Value: var method } ? method : null;
        }
    }
}
