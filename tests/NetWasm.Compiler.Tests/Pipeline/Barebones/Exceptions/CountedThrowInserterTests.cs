// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Pipeline.Barebones.Exceptions;
using NetWasm.Compiler.Tests.Analysis;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones.Exceptions;

public sealed class CountedThrowInserterTests
{
    private static readonly AssemblyIdentity Fixture = new("fixture");
    private static readonly CliTypeIdentity Every = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Failure = CliTypeIdentity.Named(Fixture, "Test", "Failure", isValueType: false);

    [Fact]
    public void AMethodThatNeitherThrowsNorCatchesIsLeftAlone()
    {
        var body = Body(new IntegerCode().Op(CilOperation.Call).Go(CilOperation.Leave, "end").Op(CilOperation.EndFinally).Label("end").Op(CilOperation.Return),
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 2, 2, 1, null, null));

        Assert.Same(body, Inserted(body));
    }

    [Fact]
    public void ABodyThatOnlyReportsAProblemIsLeftAlone()
    {
        var throws = Body(new IntegerCode().Op(CilOperation.LoadNull).Op(CilOperation.Throw));
        var missing = throws with { MissingMember = new(default, "Member", "Run", 0, "missing") };
        var undefined = throws with { UndefinedAccessor = new("Run", "undefined") };

        Assert.Same(missing, Inserted(missing));
        Assert.Same(undefined, Inserted(undefined));
    }

    [Fact]
    public void AThrowThatNeverRunsIsNoThrow()
    {
        var body = Body(new IntegerCode().Op(CilOperation.LoadNull).Op(CilOperation.Throw));
        body = body with { Instructions = body.Instructions.SetItem(1, body.Instructions[1] with { Operand = new CilOperand.NeverRuns() }) };

        Assert.Same(body, Inserted(body));
    }

    [Fact]
    public void AThrowIsCounted() => Shows("LoadNull Count Throw", [], Body(new IntegerCode().Op(CilOperation.LoadNull).Op(CilOperation.Throw)));

    [Fact]
    public void ACatchReleasesItsExceptionAtEachWayOut() => Shows(
        "Call Leave->12 Store:0 Load:0 Pop Leave->9 Load:0 Release EndFinally Load:0 Release Leave->12 LoadInt32 Return",
        ["Fault 3+3 6+3", "Catch 0+2 2+10"],
        Body(new IntegerCode().Op(CilOperation.Call).Go(CilOperation.Leave, "end").Op(CilOperation.Pop).Go(CilOperation.Leave, "end")
            .Label("end").Ld(1).Op(CilOperation.Return), Catch(0, 2, 2, 2, Every)));

    // The fault that a rethrow leaves through takes the caught throw back, and the new one stays.
    [Fact]
    public void ARethrowIsOneMoreThrow() => Shows(
        "Call Leave->11 Store:0 Load:0 Pop Load:0 Count Throw Load:0 Release EndFinally LoadInt32 Return",
        ["Fault 3+5 8+3", "Catch 0+2 2+9"], Rethrow(Every));

    [Fact]
    public void ALeaveThatStaysInTheHandlerReleasesNothing() => Shows(
        "Call Leave->15 Store:0 Load:0 Pop Leave->7 EndFinally Nop Leave->12 Load:0 Release EndFinally Load:0 Release Leave->15 LoadInt32 Return",
        ["Finally 5+1 6+1", "Fault 3+6 9+3", "Catch 0+2 2+13"],
        Body(new IntegerCode().Op(CilOperation.Call).Go(CilOperation.Leave, "end").Op(CilOperation.Pop).Go(CilOperation.Leave, "inside")
                .Op(CilOperation.EndFinally).Label("inside").Op(CilOperation.Nop).Go(CilOperation.Leave, "end").Label("end").Ld(1).Op(CilOperation.Return),
            new(CilExceptionRegionKind.Finally, 3, 1, 4, 1, null, null), Catch(0, 2, 2, 5, Every)));

    [Fact]
    public void ACleanUpAtTheHandlersEndEndsBeforeTheRelease() => Shows(
        "Call Leave->13 Store:0 Load:0 Pop Leave->10 EndFinally Load:0 Release EndFinally Load:0 Release Leave->13 LoadInt32 Return",
        ["Finally 5+1 6+1", "Fault 3+4 7+3", "Catch 0+2 2+11"],
        Body(new IntegerCode().Op(CilOperation.Call).Go(CilOperation.Leave, "end").Op(CilOperation.Pop).Go(CilOperation.Leave, "end")
                .Op(CilOperation.EndFinally).Label("end").Ld(1).Op(CilOperation.Return),
            new(CilExceptionRegionKind.Finally, 3, 1, 4, 1, null, null), Catch(0, 2, 2, 3, Every)));

    [Fact]
    public void ALeaveOutOfTwoHandlersReleasesBothExceptions() => Shows(
        "Call Leave->24 Store:0 Load:0 Pop Call Leave->17 Store:1 Load:1 Pop Leave->14 Load:1 Release EndFinally Load:1 Release Leave->21 " +
        "Leave->21 Load:0 Release EndFinally Load:0 Release Leave->24 LoadInt32 Return",
        ["Fault 8+3 11+3", "Catch 5+2 7+10", "Fault 3+15 18+3", "Catch 0+2 2+22"],
        Body(new IntegerCode().Op(CilOperation.Call).Go(CilOperation.Leave, "end").Op(CilOperation.Pop).Op(CilOperation.Call)
                .Go(CilOperation.Leave, "after").Op(CilOperation.Pop).Go(CilOperation.Leave, "end").Label("after").Go(CilOperation.Leave, "end")
                .Label("end").Ld(1).Op(CilOperation.Return),
            Catch(3, 2, 5, 2, Every), Catch(0, 2, 2, 6, Every)));

    // What no clause takes is thrown on, and that is no new throw.
    [Fact]
    public void ATypedCatchTestsTheExceptionItself() => Shows(
        "Call Leave->20 Store:0 Load:0 IsInstance Store:1 Load:1 BranchIfFalse->18 Load:1 Store:2 Load:2 Pop Load:2 Count Throw Load:2 Release EndFinally " +
        "Load:0 Throw LoadInt32 Return",
        ["Fault 10+5 15+3", "Catch 0+2 2+18"], Rethrow(Failure));

    // An exception that leaves a when condition is deleted there, and counts as false.
    [Fact]
    public void TheCatchesOfATryBecomeOne() => Shows(
        "Call Leave->44 Store:0 Load:0 IsInstance Store:1 Load:1 BranchIfFalse->19 Load:1 Store:2 Load:2 Pop Leave->16 Load:2 Release EndFinally " +
        "Load:2 Release Leave->44 Nop Load:0 Pop LoadArgument Store:3 Leave->29 Release LoadInt32 Store:3 Leave->29 Load:3 BranchIfFalse->42 Load:0 " +
        "Store:4 Load:4 Pop Leave->39 Load:4 Release EndFinally Load:4 Release Leave->44 Load:0 Throw LoadInt32 Return",
        ["Fault 10+3 13+3", "Fault 33+3 36+3", "Catch 20+5 25+4", "Catch 0+2 2+42"],
        Body(new IntegerCode().Op(CilOperation.Call).Go(CilOperation.Leave, "end").Op(CilOperation.Pop).Go(CilOperation.Leave, "end")
                .Op(CilOperation.Pop).Arg(0).Op(CilOperation.EndFilter).Op(CilOperation.Pop).Go(CilOperation.Leave, "end").Label("end").Ld(1).Op(CilOperation.Return),
            Catch(0, 2, 2, 2, Failure), new(CilExceptionRegionKind.Filter, 0, 2, 7, 2, null, 4)));

    [Fact]
    public void TheClausesOfATryFollowEachOther()
    {
        var methods = new Library().Find();
        var apart = Body(new IntegerCode().Go(CilOperation.Leave, "end").Go(CilOperation.Leave, "end").Op(CilOperation.Nop).Go(CilOperation.Leave, "end")
            .Label("end").Ld(1).Op(CilOperation.Return), Catch(0, 1, 1, 1, Failure), Catch(0, 1, 3, 1, Every));

        var failure = Assert.Throws<CompilerException>(() => new CatchMerger().Merge(new(apart), [0, 1], methods));

        Assert.Equal(DiagnosticCode.UnsupportedCil, failure.Diagnostic.Code);
        Assert.Throws<ArgumentException>(() => new CatchMerger().Merge(new(apart), [], methods));
    }

    [Fact]
    public void BodiesAreReadThroughTheRewrite()
    {
        var body = Body(new IntegerCode().Op(CilOperation.LoadNull).Op(CilOperation.Throw));
        var reader = new CountedThrowBodyReader(new OneBody(body), new Inserter());

        Assert.Equal(8 + 1, reader.ReadMethodBody(body.Method).MaxStack);
        Assert.Equal(8 + 1, reader.ReadMethodBody(body.MethodInstance!).MaxStack);
    }

    [Theory]
    [InlineData("System", "Object", true)]
    [InlineData("System", "Exception", true)]
    [InlineData("Test", "Exception", false)]
    public void ACatchOfTheBaseClassTakesEveryException(string space, string name, bool every)
    {
        Assert.Equal(every, CaughtTypes.TakesEvery(CliTypeIdentity.Named(Fixture, space, name, isValueType: false)));
        Assert.True(CaughtTypes.TakesEvery(Every));
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        var (body, methods) = (Rethrow(Every), new Library().Find());
        Assert.Throws<ArgumentNullException>(() => Inserted(null!));
        var draft = new CatchDraft(body);
        Assert.Throws<ArgumentNullException>(() => new CaughtThrowEnder().End(null!, 0, methods));
        Assert.Throws<ArgumentNullException>(() => new CaughtThrowEnder().End(draft, 0, null!));
        Assert.Throws<ArgumentNullException>(() => new CatchMerger().Merge(null!, [0], methods));
        Assert.Throws<ArgumentNullException>(() => new CatchMerger().Merge(draft, [0], null!));
        Assert.Throws<ArgumentNullException>(() => new CatchDraft(null!));
        Assert.Throws<ArgumentNullException>(() => draft.AddAfter(0, null!));
        Assert.Throws<ArgumentNullException>(() => draft.AddBefore(0, null!));
        Assert.Throws<ArgumentNullException>(() => draft.Rewrite(0, 1, null!));
        Assert.Throws<ArgumentNullException>(() => draft.ReplaceRegion(0, null!));
    }

    [Fact]
    public void MissingPartsAreRefused()
    {
        var (layout, library, ender, merger) = (new CilBodyLayout(), new Library(), new CaughtThrowEnder(), new CatchMerger());
        Assert.Throws<ArgumentNullException>("layout", () => new CountedThrowInserter(null!, library, ender, merger));
        Assert.Throws<ArgumentNullException>("methods", () => new CountedThrowInserter(layout, null!, ender, merger));
        Assert.Throws<ArgumentNullException>("catches", () => new CountedThrowInserter(layout, library, null!, merger));
        Assert.Throws<ArgumentNullException>("clauses", () => new CountedThrowInserter(layout, library, ender, null!));
        Assert.Throws<ArgumentNullException>("bodies", () => new CountedThrowBodyReader(null!, new Inserter()));
        Assert.Throws<ArgumentNullException>("throws", () => new CountedThrowBodyReader(new OneBody(Rethrow(Every)), null!));
    }

    // A try whose handler is written before it ends where the outer handler does.
    [Fact]
    public void ATryAtTheHandlersEndEndsBeforeTheRelease()
    {
        var inserted = Inserted(Body(new IntegerCode().Op(CilOperation.Call).Go(CilOperation.Leave, "end").Op(CilOperation.Pop).Go(CilOperation.Branch, "inner")
                .Op(CilOperation.EndFinally).Label("inner").Op(CilOperation.Nop).Go(CilOperation.Leave, "end").Label("end").Ld(1).Op(CilOperation.Return),
            new(CilExceptionRegionKind.Finally, 5, 2, 4, 1, null, null), Catch(0, 2, 2, 5, Every)));

        var (inner, fault) = (inserted.ExceptionRegions[0], inserted.ExceptionRegions[1]);
        Assert.Equal((CilExceptionRegionKind.Finally, CilExceptionRegionKind.Fault), (inner.Kind, fault.Kind));
        Assert.Equal(fault.HandlerOffset, inner.TryOffset + inner.TryLength);
        Assert.Equal(fault.HandlerOffset, fault.TryOffset + fault.TryLength);
    }

    [Fact]
    public void ABodyThatWasReadHasItsMethodsInstance() =>
        Assert.Throws<InvalidOperationException>(() => Inserted(Rethrow(Every) with { MethodInstance = null }));

    private static CilMethodBody Rethrow(CliTypeIdentity type) =>
        Body(new IntegerCode().Op(CilOperation.Call).Go(CilOperation.Leave, "end").Op(CilOperation.Pop).Op(CilOperation.Rethrow)
            .Label("end").Ld(1).Op(CilOperation.Return), Catch(0, 2, 2, 2, type));

    private static CilExceptionRegion Catch(int start, int length, int handler, int handlerLength, CliTypeIdentity type) =>
        new(CilExceptionRegionKind.Catch, start, length, handler, handlerLength, null, null) { CatchTypeIdentity = type };

    private static CilMethodBody Body(IntegerCode code, params CilExceptionRegion[] regions)
    {
        var body = code.Body(regions: _ => regions);
        return body with { MethodInstance = new(body.Method, Failure, [], body.Method.Signature) };
    }

    private static CilMethodBody Inserted(CilMethodBody body) =>
        new CountedThrowInserter(new CilBodyLayout(), new Library(), new CaughtThrowEnder(), new CatchMerger()).Insert(body);

    private static void Shows(string code, string[] regions, CilMethodBody body)
    {
        var inserted = Inserted(body);

        Assert.Equal(code, string.Join(" ", inserted.Instructions.Select(static instruction => instruction switch
        {
            { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index index } => $"Store:{index.Value}",
            { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index index } => $"Load:{index.Value}",
            { Operand: CilOperand.BranchTarget target } => $"{instruction.Operation}->{target.Offset}",
            { Operand: CilOperand.MethodInstance { Value: var method } } => method.Definition.Name,
            _ => $"{instruction.Operation}",
        })));
        Assert.Equal(regions, inserted.ExceptionRegions.Select(static region =>
            $"{region.Kind} {region.TryOffset}+{region.TryLength} {region.HandlerOffset}+{region.HandlerLength}"));
    }

    private sealed class Library : IThrownExceptionMethodFinder
    {
        public ThrownExceptionMethods Find() => new(Method("Count", 1), Method("Release", 2));

        private static MethodInstanceModel Method(string name, int token)
        {
            var signature = new MethodSignatureModel(CliValueKind.Void, [CliValueKind.ManagedReference]);
            return new(new(new(Fixture, 0x06000010 + token), new(Fixture, 0x02000009), name, true, signature, 1), Failure, [], signature);
        }
    }

    private sealed class OneBody(CilMethodBody body) : IMethodBodyReader
    {
        public CilMethodBody ReadMethodBody(MethodDefinitionModel method) => body;

        public CilMethodBody ReadMethodBody(MethodInstanceModel method) => body;
    }

    private sealed class Inserter : ICountedThrowInserter
    {
        public CilMethodBody Insert(CilMethodBody body) => body with { MaxStack = body.MaxStack + 1 };
    }
}
