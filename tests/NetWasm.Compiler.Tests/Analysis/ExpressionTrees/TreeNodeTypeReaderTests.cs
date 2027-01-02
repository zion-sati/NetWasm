// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Delegates;
using NetWasm.Compiler.Analysis.ExpressionTrees;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.CompositeFormats.HexHoles;
using static NetWasm.Compiler.Tests.Analysis.ExpressionTrees.TreeCodeFixture;

namespace NetWasm.Compiler.Tests.Analysis.ExpressionTrees;

// The type of a node is read from the token the code that builds it loads.
public sealed class TreeNodeTypeReaderTests
{
    private static readonly CliTypeIdentity Info = HandlerCode.Type("System.Reflection", "MethodInfo");
    private static readonly CliTypeIdentity Int = HandlerCode.Int;
    private static readonly InvokedDelegatesFixture Handler = new(new MethodSignatureModel(Int, []));
    private static readonly CliTypeIdentity Delegate = Handler.Handler.Identity;
    private static readonly CliTypeIdentity Open = CliTypeIdentity.GenericParameter(method: true, 0);

    [Theory]
    [InlineData("Constant")]
    [InlineData("Convert")]
    [InlineData("TypeAs")]
    public void ANodeMadeWithItsTypeHasIt(string factory) =>
        Assert.Equal(Delegate, Read(TypeOf(new HandlerCode().Null(), Delegate).Call(Method(factory, Node, Node, SystemType), pops: 2, pushes: 1)));

    [Fact]
    public void AParameterIsReadFromTheLocalItIsKeptIn()
    {
        Assert.Equal(Delegate, Read(Parameter(new(), Delegate).Store(3).Load(3)));
        Assert.Equal(Delegate, Read(Parameter(new HandlerCode().Null().Store(3), Delegate).Store(3).Load(3)));
        Assert.Null(Read(Parameter(new(), Delegate).Store(3).Load(4)));
        Assert.Null(Read(Parameter(Parameter(new(), Delegate).Store(3), Int).Store(3).Load(3)));
        // The store follows the load, as in a loop, or its value is another's on some path.
        Assert.Null(Read(Parameter(new HandlerCode().Load(3), Delegate).Store(3), node: 0));
        Assert.Null(Read(Parameter(new(), Delegate).Merged().Store(3).Load(3)));
        Assert.Null(Read(new HandlerCode().Argument()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFieldHasItsOwnType(bool withDeclaringType)
    {
        HandlerCode Field(CilOperation operation, string method)
        {
            var code = new HandlerCode().Null().Add(operation, new CilOperand.FieldInstance(new(
                new(new(HandlerCode.Assembly, 0x04000001), new(HandlerCode.Assembly, 0x02000001), "Field", CliValueKind.ManagedReference, false), Node, Delegate)));
            if (withDeclaringType) code.Add(CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Node));
            return code.Call(Method(method, TreeCodeFixture.Field, TreeCodeFixture.Field), pops: withDeclaringType ? 2 : 1, pushes: 1)
                .Call(Method("Field", Node, Node, TreeCodeFixture.Field), pops: 2, pushes: 1);
        }

        Assert.Equal(Delegate, Read(Field(CilOperation.LoadFieldToken, "GetFieldFromHandle")));
        Assert.Null(Read(Field(CilOperation.LoadStaticField, "GetFieldFromHandle")));
        Assert.Null(Read(Field(CilOperation.LoadFieldToken, "Other")));
        Assert.Null(Read(new HandlerCode().Argument().Merged().Call(Method("Field", Node, Node, TreeCodeFixture.Field), pops: 1, pushes: 1)));
        Assert.Null(Read(new HandlerCode().Argument().Argument().Call(Method("Field", Node, Node, TreeCodeFixture.Field), pops: 2, pushes: 1)));
        Assert.Null(Read(new HandlerCode().Call(Method("GetFieldFromHandle", TreeCodeFixture.Field), pops: 0, pushes: 1)
            .Call(Method("Field", Node, TreeCodeFixture.Field, TreeCodeFixture.Field), pops: 1, pushes: 1)));
    }

    [Fact]
    public void APropertyOrACallHasItsMethodsResult()
    {
        Assert.Equal(Delegate, Read(MethodToken(new HandlerCode().Null(), Delegate).Call(Method("Property", Node, Node, Info), pops: 2, pushes: 1)));
        Assert.Equal(Delegate, Read(MethodToken(new HandlerCode().Null(), Delegate).Null().Call(Method("Call", Node, Node, Info, Node), pops: 3, pushes: 1)));
        Assert.Equal(Delegate, Read(MethodToken(new(), Delegate).Null().Call(Method("Call", Node, Info, Node), pops: 2, pushes: 1)));
        Assert.Null(Read(new HandlerCode().Argument().Argument().Call(Method("Property", Node, Node, Info), pops: 2, pushes: 1)));
        Assert.Null(Read(new HandlerCode().Argument().Argument().Call(Method("Call", Node, Info, Node), pops: 2, pushes: 1)));
        Assert.Null(Read(new HandlerCode().Argument().Merged().Call(Method("Call", Node, Info), pops: 1, pushes: 1)));
    }

    [Fact]
    public void AnElementHasItsArraysElementType()
    {
        HandlerCode Element(CliTypeIdentity type) =>
            Parameter(new(), type).Null().Call(Method("ArrayIndex", Node, Node, Node), pops: 2, pushes: 1);

        Assert.Equal(Delegate, Read(Element(CliTypeIdentity.SzArray(Delegate))));
        Assert.Null(Read(Element(Delegate)));
        Assert.Null(Read(new HandlerCode().Argument().Merged().Null().Call(Method("ArrayIndex", Node, Node, Node), pops: 2, pushes: 1)));
    }

    [Fact]
    public void AChoiceHasItsValuesType()
    {
        Assert.Equal(Delegate, Read(Parameter(new HandlerCode().Null(), Delegate).Null().Call(Method("Condition", Node, Node, Node, Node), pops: 3, pushes: 1)));
        Assert.Equal(Delegate, Read(Parameter(new(), Delegate).Null().Call(Method("Coalesce", Node, Node, Node), pops: 2, pushes: 1)));
    }

    [Fact]
    public void AnInvocationHasItsDelegatesResult()
    {
        HandlerCode Invoke(CliTypeIdentity type) => Parameter(new(), type).Null().Call(Method("Invoke", Node, Node, Node), pops: 2, pushes: 1);

        Assert.Equal(Int, Read(Invoke(Delegate)));
        Assert.Null(Read(Invoke(Int)));
        Assert.Null(Read(new HandlerCode().Argument().Null().Call(Method("Invoke", Node, Node, Node), pops: 2, pushes: 1)));
    }

    [Fact]
    public void AnyOtherNodeHasNoType()
    {
        Assert.Null(Read(Parameter(new(), Open)));
        Assert.Null(Read(Parameter(new(), Delegate).Call(Method("Quote", Node, Node), pops: 1, pushes: 1)));
        Assert.Null(Read(TypeOf(new(), Delegate).Call(Method("Parameter", SystemType, SystemType), pops: 1, pushes: 1)));
        Assert.Null(Read(new HandlerCode().Add(CilOperation.Call)));
        Assert.Null(Read(new HandlerCode().Argument().Merged().Call(Method("Parameter", Node, SystemType), pops: 1, pushes: 1)));
        Assert.Null(Read(new HandlerCode().Argument().Argument().Call(Method("Parameter", Node, SystemType), pops: 1, pushes: 1)));
        // The type comes from another method, or from no token.
        Assert.Null(Read(new HandlerCode().Null().Call(Method("GetTypeFromHandle", SystemType, SystemType), pops: 1, pushes: 1)
            .Call(Method("Parameter", Node, SystemType), pops: 1, pushes: 1)));
        Assert.Null(Read(new HandlerCode().Null().Call(Method("GetTypeFromHandle", Node, SystemType), pops: 1, pushes: 1)
            .Call(Method("Parameter", Node, SystemType), pops: 1, pushes: 1)));
        Assert.Null(Read(new HandlerCode().Null().Call(Method("GetType", SystemType, SystemType), pops: 1, pushes: 1)
            .Call(Method("Parameter", Node, SystemType), pops: 1, pushes: 1)));
        Assert.Null(Read(new HandlerCode().Null().Add(CilOperation.Call, pops: 1).Call(Method("Parameter", Node, SystemType), pops: 1, pushes: 1)));
        Assert.Null(Read(Parameter(new(), Delegate).Call(Method("Coalesce", Node, Node), pops: 1, pushes: 1).Unreached()));
    }

    [Fact]
    public void ItNeedsItsCollaboratorsAndCode()
    {
        var methods = new OperandMethods();
        var symbols = new TreeCodeFixture(new());
        var treeMethods = new TreeMethodReader(methods, symbols);
        Assert.Throws<ArgumentNullException>("calledMethods", () => new TreeNodeTypeReader(null!, treeMethods, Handler, symbols));
        Assert.Throws<ArgumentNullException>("treeMethods", () => new TreeNodeTypeReader(methods, null!, Handler, symbols));
        Assert.Throws<ArgumentNullException>("invokes", () => new TreeNodeTypeReader(methods, treeMethods, null!, symbols));
        Assert.Throws<ArgumentNullException>("symbols", () => new TreeNodeTypeReader(methods, treeMethods, Handler, null!));
        Assert.Throws<ArgumentNullException>("code", () => new TreeNodeTypeReader(methods, treeMethods, Handler, symbols).Read(null!, 0));
    }

    // Expression.Parameter(typeof(type))
    private static HandlerCode Parameter(HandlerCode code, CliTypeIdentity type) =>
        TypeOf(code, type).Call(Method("Parameter", Node, SystemType), pops: 1, pushes: 1);

    // The type of the node the code's last instruction, or the one named, pushes.
    private static CliTypeIdentity? Read(HandlerCode code, int? node = null)
    {
        var fixture = new TreeCodeFixture(code);
        var methods = new OperandMethods();
        return new TreeNodeTypeReader(methods, new TreeMethodReader(methods, fixture), Handler, fixture).Read(fixture.Tree(), node ?? code.Count - 1);
    }
}
