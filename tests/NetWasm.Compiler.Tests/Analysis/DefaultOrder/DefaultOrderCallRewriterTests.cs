// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.DefaultOrder;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.KnownArguments;
using static NetWasm.Compiler.Tests.Analysis.KnownArguments.KnownArgumentTestKit;

namespace NetWasm.Compiler.Tests.Analysis.DefaultOrder;

public sealed class DefaultOrderCallRewriterTests
{
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Helpers = HelpersIn(new AssemblyIdentity(CoreLibrary.Name));

    private static CliTypeIdentity HelpersIn(AssemblyIdentity assembly) =>
        CliTypeIdentity.Named(assembly, "System.Runtime.CompilerServices", "RuntimeHelpers", isValueType: false);

    private static MethodInstanceModel Test(params CliTypeIdentity[] arguments) =>
        Method("IsDefaultOrder", 90, 1, declaringType: Helpers) with { MethodArguments = [.. arguments] };

    private static DefaultOrderCallRewriter Rewriter(Classifier classifier, Resolver? comparers = null) =>
        new(KnownArgumentTestKit.Resolver.Instance, Analyzer(), Values(), comparers ?? new Resolver(), classifier);

    // ldnull; ldftn target; newobj Compare(object, IntPtr); call IsDefaultOrder; pop; ret
    private static CilMethodBody Sorting(MethodInstanceModel target, MethodInstanceModel test) => Body(Method("Sort", 1, 1),
        Row(CilOperation.LoadNull, 0), Calls(CilOperation.LoadFunction, target, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2),
        Calls(CilOperation.Call, test, 1), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));

    private static void AssertAnswered(CilMethodBody rewritten, int index, bool answer)
    {
        Assert.Equal(CilOperation.Pop, rewritten.Instructions[index].Operation);
        Assert.Equal(CilOperation.LoadInt32, rewritten.Instructions[index + 1].Operation);
        Assert.Equal(answer ? 1 : 0, Assert.IsType<CilOperand.ConstantI4>(rewritten.Instructions[index + 1].Operand).Value);
    }

    // The values are the last two parameters: a static method's own two, or those after the target or first argument it
    // is closed over.
    [Theory]
    [InlineData(true, 2, 0, true)]
    [InlineData(true, 3, 1, true)]
    [InlineData(false, 2, 1, true)]
    [InlineData(true, 2, 0, false)]
    public void ACallOverAKnownDelegateIsAnsweredByItsMethod(bool isStatic, int parameters, int first, bool answer)
    {
        var target = Method("Compare", 50, parameters, isStatic);
        var classifier = new Classifier(answer);
        var body = Sorting(target, Test(Int));

        var rewritten = Rewriter(classifier).Rewrite(body);

        AssertAnswered(rewritten, 3, answer);
        Assert.Equal([CilOperation.Pop, CilOperation.Return], rewritten.Instructions[5..].Select(static instruction => instruction.Operation));
        Assert.Equal((target, first, Int), Assert.Single(classifier.Asked));
    }

    // One value, or a delegate the body does not make, answers false without reading a method.
    [Fact]
    public void AComparisonTheCompilerCannotReadIsFalse()
    {
        var classifier = new Classifier(true);
        AssertAnswered(Rewriter(classifier).Rewrite(Sorting(Method("Compare", 50, 1), Test(Int))), 3, false);
        var passed = Body(Method("Sort", 1, 1),
            Argument(0, 0), Calls(CilOperation.Call, Test(Int), 1), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));
        AssertAnswered(Rewriter(classifier).Rewrite(passed), 1, false);
        Assert.Empty(classifier.Asked);
    }

    // A copy made for a comparison its caller passes knows it as its argument; a body read with no method instance knows
    // no argument.
    [Fact]
    public void AComparisonACopyKnowsIsAnsweredByItsMethod()
    {
        var target = Method("Compare", 50, 2);
        var classifier = new Classifier(true);
        var copy = Body(Copy(Method("Sort", 1, 1), new KnownArgument(0, new KnownDelegateObject(Comparison, target))),
            Argument(0, 0), Calls(CilOperation.Call, Test(Int), 1), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));

        AssertAnswered(Rewriter(classifier).Rewrite(copy), 1, true);

        var unowned = copy with { MethodInstance = null };
        Written(unowned, 0, 1, 1, 0);
        AssertAnswered(Rewriter(classifier).Rewrite(unowned), 1, false);
        Assert.Equal((target, 0, Int), Assert.Single(classifier.Asked));
    }

    // A call no path reaches has no entry stack, and a value two paths push is no one value: both answer false.
    [Fact]
    public void AnUnreachedCallOrAJoinedValueIsFalse()
    {
        var target = Method("Compare", 50, 2);
        var classifier = new Classifier(true);
        var afterReturn = Body(Method("Sort", 1, 1),
            Row(CilOperation.Return, 0),
            Row(CilOperation.LoadNull, 0), Calls(CilOperation.LoadFunction, target, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2),
            Calls(CilOperation.Call, Test(Int), 1), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));
        var validator = new Validator();
        validator.Unreached.UnionWith([1, 2, 3, 4, 5, 6]);
        var unreached = new DefaultOrderCallRewriter(KnownArgumentTestKit.Resolver.Instance,
            new KnownValueBodyAnalyzer(Graphs(), validator, Origins(), new ReachingStores(StoredSlots.Arguments), StoredSlots.Arguments), Values(),
            new Resolver(), classifier);
        AssertAnswered(unreached.Rewrite(afterReturn), 4, false);

        var joined = Body(Method("Sort", 1, 1),
            Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(9)),
            Row(CilOperation.LoadNull, 0), Calls(CilOperation.LoadFunction, target, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2),
            Row(CilOperation.Branch, 1, new CilOperand.BranchTarget(12)),
            Row(CilOperation.Nop, 0), Row(CilOperation.Nop, 0), Row(CilOperation.Nop, 0),
            Row(CilOperation.LoadNull, 0), Calls(CilOperation.LoadFunction, target, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2),
            Calls(CilOperation.Call, Test(Int), 1), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));
        AssertAnswered(Rewriter(classifier).Rewrite(joined), 12, false);
        Assert.Empty(classifier.Asked);
    }

    // A value-type comparer is read as the Compare dispatch reaches on its type, whose values follow its this.
    [Fact]
    public void AValueTypeComparerIsAnsweredByItsCompare()
    {
        var compare = Method("Compare", 60, 2, isStatic: false);
        var classifier = new Classifier(true);
        var comparers = new Resolver { Compare = compare };
        var body = Body(Method("Sort", 1, 1),
            Argument(0, 0), Calls(CilOperation.Call, Test(Int, Point), 1), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));

        AssertAnswered(Rewriter(classifier, comparers).Rewrite(body), 1, true);

        Assert.Equal((Point, Int), Assert.Single(comparers.Asked));
        Assert.Equal((compare, 1, Int), Assert.Single(classifier.Asked));
    }

    // A comparer of a reference type, an open one, or one with no Compare of its own IL answers false.
    [Fact]
    public void OtherComparersAreFalse()
    {
        var classifier = new Classifier(true);
        var comparers = new Resolver();
        CilMethodBody Passing(CliTypeIdentity comparer) => Body(Method("Sort", 1, 1),
            Argument(0, 0), Calls(CilOperation.Call, Test(Int, comparer), 1), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));

        AssertAnswered(Rewriter(classifier, comparers).Rewrite(Passing(Square)), 1, false);
        AssertAnswered(Rewriter(classifier, comparers).Rewrite(Passing(CliTypeIdentity.GenericParameter(false, 0))), 1, false);
        AssertAnswered(Rewriter(classifier, comparers).Rewrite(Passing(Point)), 1, false);

        Assert.Equal((Point, Int), Assert.Single(comparers.Asked));
        Assert.Empty(classifier.Asked);
    }

    // An open element is answered false before anything is read; each call in a body is answered.
    [Fact]
    public void AnOpenElementIsFalseAndEveryCallIsAnswered()
    {
        var target = Method("Compare", 50, 2);
        var classifier = new Classifier(true);
        var body = Body(Method("Sort", 1, 1),
            Row(CilOperation.LoadNull, 0), Calls(CilOperation.LoadFunction, target, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2),
            Calls(CilOperation.Call, Test(CliTypeIdentity.GenericParameter(true, 0)), 1), Row(CilOperation.Pop, 1),
            Row(CilOperation.LoadNull, 0), Calls(CilOperation.LoadFunction, target, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2),
            Calls(CilOperation.Call, Test(Int), 1), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));

        var rewritten = Rewriter(classifier).Rewrite(body);

        AssertAnswered(rewritten, 3, false);
        AssertAnswered(rewritten, 9, true);
        Assert.Equal((target, 0, Int), Assert.Single(classifier.Asked));
    }

    // A method of another name or type, and every other instruction, stays as it is.
    [Fact]
    public void OtherCallsStay()
    {
        var target = Method("Compare", 50, 2);
        var classifier = new Classifier(true);
        // A program's own RuntimeHelpers, such as a polyfill, is its own: its IsDefaultOrder does whatever it wrote.
        var namesake = Test(Int) with { DeclaringType = HelpersIn(Assembly) };
        var array = CliTypeIdentity.Named(new AssemblyIdentity(CoreLibrary.Name), "System", "Array", isValueType: false);
        var elsewhere = Test(Int) with { DeclaringType = array };
        var named = Test(Int) with { Definition = Test(Int).Definition with { Name = "IsDefault" } };
        var unbound = Test();

        foreach (var call in new[] { namesake, elsewhere, named, unbound })
        {
            var body = Sorting(target, call);
            Assert.Same(body, Rewriter(classifier).Rewrite(body));
        }
        var virtualCall = Body(Method("Sort", 1, 1),
            Argument(0, 0), Calls(CilOperation.CallVirtual, Test(Int), 1), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));
        Assert.Same(virtualCall, Rewriter(classifier).Rewrite(virtualCall));
        Assert.Empty(classifier.Asked);
        Assert.Throws<ArgumentNullException>(() => Rewriter(classifier).Rewrite(null!));
    }

    internal sealed class Classifier(bool answer) : IDefaultOrderClassifier
    {
        internal List<(MethodInstanceModel, int, CliTypeIdentity)> Asked { get; } = [];

        public bool OrdersAsDefault(MethodInstanceModel comparison, int first, CliTypeIdentity element)
        {
            Asked.Add((comparison, first, element));
            return answer;
        }
    }

    internal sealed class Resolver : IComparerCompareResolver
    {
        internal MethodInstanceModel? Compare { get; init; }

        internal List<(CliTypeIdentity, CliTypeIdentity)> Asked { get; } = [];

        public MethodInstanceModel? Resolve(CliTypeIdentity comparer, CliTypeIdentity element)
        {
            Asked.Add((comparer, element));
            return Compare;
        }
    }
}
