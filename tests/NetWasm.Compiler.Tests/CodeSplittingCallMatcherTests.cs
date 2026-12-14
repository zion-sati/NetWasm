// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Splitting;

namespace NetWasm.Compiler.Tests;

// The split-call matcher reads a LoadAsync call's piece name and lambda back from the IL C# writes for
// `LazyModule.LoadAsync("name", () => ...)`, and says why a call it cannot split is not one. Each test hand-builds that
// IL; each instruction is one byte long, so an instruction's offset is its index.
public sealed class CodeSplittingCallMatcherTests
{
    private static readonly AssemblyIdentity Assembly = new("Splitting");
    private static readonly EntityKey Type = new(Assembly, 0x02000001);
    private static readonly EntityKey Lambda = new(Assembly, 0x06000001);
    private static readonly EntityKey Work = new(Assembly, 0x06000002);
    private static readonly EntityKey DelegateConstructor = new(Assembly, 0x06000003);
    private static readonly EntityKey LoadAsync = new(Assembly, 0x06000004);
    private static readonly EntityKey Twice = new(Assembly, 0x06000005);
    private static readonly EntityKey Touch = new(Assembly, 0x06000006);
    private static readonly EntityKey BoxConstructor = new(Assembly, 0x06000007);
    private static readonly EntityKey CallDirect = new(Assembly, 0x06000008);
    private static readonly EntityKey CallDirectVirtual = new(Assembly, 0x06000009);
    private static readonly EntityKey ContextsMayChange = new(Assembly, 0x0600000a);
    private static readonly EntityKey Unknown = new(Assembly, 0x060000ff);
    private static readonly EntityKey Cache = new(Assembly, 0x04000001);
    private static readonly EntityKey Singleton = new(Assembly, 0x04000002);
    private static readonly EntityKey Saved = new(Assembly, 0x04000003);
    private static readonly EntityKey Field = new(Assembly, 0x04000004);
    private static readonly EntityKey Unnamed = new(Assembly, 0x04000005);

    private static readonly IReadOnlyDictionary<EntityKey, MethodDefinitionModel> Methods = new[]
    {
        Method(Lambda, "<Main>b__0_0", isStatic: false, CliValueKind.ManagedReference),
        Method(Work, "Work", isStatic: true, CliValueKind.ManagedReference),
        Method(DelegateConstructor, ".ctor", isStatic: false, CliValueKind.Void, CliValueKind.ManagedReference, CliValueKind.NativeInt),
        Method(LoadAsync, "LoadAsync", isStatic: true, CliValueKind.ManagedReference, CliValueKind.ManagedReference, CliValueKind.ManagedReference),
        Method(Twice, "Twice", isStatic: true, CliValueKind.I4, CliValueKind.I4),
        Method(Touch, "Touch", isStatic: false, CliValueKind.Void),
        Method(BoxConstructor, ".ctor", isStatic: false, CliValueKind.Void, CliValueKind.I4),
        Method(CallDirect, "CallDirect", isStatic: true, CliValueKind.ManagedReference, CliValueKind.NativeInt),
        Method(CallDirectVirtual, "CallDirectVirtual", isStatic: true, CliValueKind.ManagedReference),
        Method(ContextsMayChange, "ContextsMayChange", isStatic: true, CliValueKind.I4),
    }.ToDictionary(method => method.Key);

    private static readonly Dictionary<EntityKey, string> Fields = new()
    {
        [Cache] = "<>9__0_0",
        [Singleton] = "<>9",
        [Saved] = "s_saved",
        [Field] = "_value",
    };

    // The body argument C# writes for a lambda that captures a closure object in local 0.
    private static readonly (CilOperation, CilOperand)[] ClosureBody =
    [
        (CilOperation.LoadLocal, new CilOperand.Index(0)),
        (CilOperation.LoadFunction, new CilOperand.Entity(Lambda)),
        (CilOperation.NewObject, new CilOperand.Entity(DelegateConstructor)),
    ];

    [Fact]
    public void ReadsAStaticLambdaThatCSharpCachesInAField()
    {
        var result = Match(
            Name("reports"),
            (CilOperation.LoadStaticField, new CilOperand.Entity(Cache)),
            Plain(CilOperation.Duplicate),
            (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(10)),
            Plain(CilOperation.Pop),
            (CilOperation.LoadStaticField, new CilOperand.Entity(Singleton)),
            (CilOperation.LoadFunction, new CilOperand.Entity(Lambda)),
            (CilOperation.NewObject, new CilOperand.Entity(DelegateConstructor)),
            Plain(CilOperation.Duplicate),
            (CilOperation.StoreStaticField, new CilOperand.Entity(Cache)),
            Call(LoadAsync));

        Assert.Equal(("reports", Lambda, (string?)null), result);
    }

    [Fact]
    public void ReadsALambdaThatCapturesAClosure()
    {
        Assert.Equal(("reports", Lambda, (string?)null), Match([Name("reports"), .. ClosureBody, Call(LoadAsync)]));
    }

    [Fact]
    public void ALibraryPassingOnItsOwnArgumentsIsNotACallToSplit()
    {
        var result = Match(
            (CilOperation.LoadArgument, new CilOperand.Index(0)),
            (CilOperation.LoadArgument, new CilOperand.Index(1)),
            Call(LoadAsync));

        Assert.Equal((null, default, null), result);
    }

    [Fact]
    public void ABodyTheCallDidNotMakeIsNotSplit()
    {
        var passed = Match(Name("reports"), (CilOperation.LoadArgument, new CilOperand.Index(1)), Call(LoadAsync));
        var nothingBefore = Match((CilOperation.NewObject, new CilOperand.Entity(DelegateConstructor)), Call(LoadAsync));

        Assert.Equal((null, default, "its body is not a delegate made at the call."), passed);
        Assert.Equal((null, default, "its body is not a delegate made at the call."), nothingBefore);
    }

    [Theory]
    [InlineData(0x06000002)]
    [InlineData(0x060000ff)]
    public void AMethodGroupOrAnUnknownMethodIsNotALambda(int token)
    {
        var result = Match(
            Name("reports"),
            Plain(CilOperation.LoadNull),
            (CilOperation.LoadFunction, new CilOperand.Entity(new EntityKey(Assembly, token))),
            (CilOperation.NewObject, new CilOperand.Entity(DelegateConstructor)),
            Call(LoadAsync));

        Assert.Equal((null, default, "its body is not a lambda (a method group or local function can run elsewhere too)."), result);
    }

    [Fact]
    public void ADelegateAlsoStoredInAFieldCanRunWithoutThePiece()
    {
        var result = Match([
            Name("reports"), .. ClosureBody,
            Plain(CilOperation.Duplicate), (CilOperation.StoreStaticField, new CilOperand.Entity(Saved)),
            Call(LoadAsync)]);

        Assert.Equal((null, default, "its body's delegate is also stored in a field, so it can run without the piece."), result);
        // A field whose name is not known is not C#'s cache either.
        var unnamed = Match([
            Name("reports"), .. ClosureBody,
            Plain(CilOperation.Duplicate), (CilOperation.StoreStaticField, new CilOperand.Entity(Unnamed)),
            Call(LoadAsync)]);
        Assert.Equal(result, unnamed);
    }

    [Fact]
    public void ANameThatIsNotAConstantStringIsNotRead()
    {
        var local = Match([(CilOperation.LoadLocal, new CilOperand.Index(1)), .. ClosureBody, Call(LoadAsync)]);
        // Nothing before the delegate's ldftn: no closure value, so no name either.
        var none = Match(
            (CilOperation.LoadFunction, new CilOperand.Entity(Lambda)),
            (CilOperation.NewObject, new CilOperand.Entity(DelegateConstructor)),
            Call(LoadAsync));

        Assert.Equal((null, default, "its piece name is not a constant string."), local);
        Assert.Equal((null, default, "its piece name is not a constant string."), none);
    }

    // `LoadAsync(flag ? "a" : "b", ...)`: the name's ldstr is one arm; a branch from the other lands after it.
    [Fact]
    public void AConditionalNameIsNotAConstantString()
    {
        var result = Match([
            (CilOperation.LoadArgument, new CilOperand.Index(0)),
            (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
            Name("b"),
            (CilOperation.Branch, new CilOperand.BranchTarget(5)),
            Name("a"),
            .. ClosureBody,
            Call(LoadAsync)]);

        Assert.Equal((null, default, "its piece name is not a constant string."), result);
    }

    [Theory]
    [InlineData("a", true)]
    [InlineData("reports-2", true)]
    [InlineData("0day", true)]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", true)]
    [InlineData("", false)]
    [InlineData("-reports", false)]
    [InlineData("Reports", false)]
    [InlineData("re_ports", false)]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", false)]
    public void APieceNameIsOneTo64LowercaseLettersDigitsAndHyphens(string name, bool valid)
    {
        var result = Match([Name(name), .. ClosureBody, Call(LoadAsync)]);

        Assert.Equal(valid
            ? (name, Lambda, null)
            : (null, default, $"its piece name '{name}' is not 1 to 64 lowercase letters, digits and hyphens starting with a letter or digit."),
            result);
    }

    // A [LazyLoadForwarder] method's arguments after its body are read back, whatever simple value each is.
    [Fact]
    public void SkipsAForwardersArgumentsAfterTheBody()
    {
        var result = Match(trailing: 4, [
            Name("reports"), .. ClosureBody,
            // Twice(local 2)
            (CilOperation.LoadLocal, new CilOperand.Index(2)),
            Call(Twice),
            // (long)(this._value + 1)
            (CilOperation.LoadArgument, new CilOperand.Index(0)),
            (CilOperation.LoadField, new CilOperand.Entity(Field)),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Plain(CilOperation.Add),
            Plain(CilOperation.ConvertInt64),
            // new Box(3)
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
            (CilOperation.NewObject, new CilOperand.Entity(BoxConstructor)),
            // local 3, after local 4's Touch()
            (CilOperation.LoadLocal, new CilOperand.Index(3)),
            (CilOperation.LoadLocal, new CilOperand.Index(4)),
            (CilOperation.CallVirtual, new CilOperand.Entity(Touch)),
            Plain(CilOperation.Nop),
            Call(LoadAsync)]);

        Assert.Equal(("reports", Lambda, (string?)null), result);
    }

    public static TheoryData<string, (CilOperation, CilOperand)[]> UnreadableArguments => new()
    {
        { "dup", [(CilOperation.LoadLocal, new CilOperand.Index(2)), Plain(CilOperation.Duplicate)] },
        { "an unknown method", [(CilOperation.LoadLocal, new CilOperand.Index(2)), Call(Unknown)] },
        { "a call without a method", [(CilOperation.Call, new CilOperand.None())] },
    };

    [Theory]
    [MemberData(nameof(UnreadableArguments))]
    public void AnArgumentAfterTheBodyThatIsNotASimpleValueStopsTheMatch(string argument, (CilOperation, CilOperand)[] code)
    {
        Assert.NotEmpty(argument);
        var result = Match(trailing: 1, [(CilOperation.LoadNull, new CilOperand.None()), .. ClosureBody, .. code, Call(LoadAsync)]);

        Assert.Equal((null, default, "an argument after its body is not a simple value (use a local for it)."), result);
    }

    // The method's first instruction is reached before the arguments after the body are all read.
    [Fact]
    public void ArgumentsAfterTheBodyThatStartBeforeTheMethodStopTheMatch()
    {
        var result = Match(trailing: 1, [Call(Twice), Call(LoadAsync)]);

        Assert.Equal((null, default, "an argument after its body is not a simple value (use a local for it)."), result);
    }

    // A branch from after the call back into the arguments after the body: another way in.
    [Fact]
    public void AnArgumentAfterTheBodyEnteredFromOutsideStopsTheMatch()
    {
        var body = Body([
            Name("reports"), .. ClosureBody,
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            Call(LoadAsync),
            (CilOperation.Branch, new CilOperand.BranchTarget(5))]);

        var result = new SplitCallMatcher().Match(body, new IncomingBranches(body), 6, Methods, FieldName, trailing: 2);

        Assert.Equal((null, default, "an argument after its body is not a simple value (use a local for it)."), result);
    }

    // An await that the runtime-async lowering turned into a CallDirect or CallDirectVirtual request: the call's
    // arguments come before the request.
    [Fact]
    public void ReadsTheArgumentsBeforeARuntimeAsyncRequest()
    {
        var direct = Match([
            Name("reports"), .. ClosureBody,
            (CilOperation.LoadFunction, new CilOperand.Entity(LoadAsync)), Call(CallDirect),
            Call(LoadAsync)]);
        var virtualRequest = Match([Name("reports"), .. ClosureBody, Call(CallDirectVirtual), Call(LoadAsync)]);
        // Where the callee runs a separate body: ContextsMayChange, brtrue, ldc.i4, call <body>, br, then the request.
        // The body is called directly or, as an instance method, through callvirt.
        (string? Piece, EntityKey Lambda, string? Reason) Separate(CilOperation call) => Match([
            Name("reports"), .. ClosureBody,
            Call(ContextsMayChange),
            (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(9)),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            (call, new CilOperand.Entity(Twice)),
            (CilOperation.Branch, new CilOperand.BranchTarget(11)),
            (CilOperation.LoadFunction, new CilOperand.Entity(LoadAsync)), Call(CallDirect),
            Call(LoadAsync)]);

        Assert.Equal(("reports", Lambda, (string?)null), direct);
        Assert.Equal(("reports", Lambda, (string?)null), virtualRequest);
        Assert.Equal(("reports", Lambda, (string?)null), Separate(CilOperation.Call));
        Assert.Equal(("reports", Lambda, (string?)null), Separate(CilOperation.CallVirtual));
    }

    // A CallDirect that no ldftn names is not a request: it is the last argument's own call, which is not a delegate.
    [Fact]
    public void ACallDirectWithoutItsFunctionIsAnOrdinaryCall()
    {
        var result = Match([Name("reports"), (CilOperation.LoadLocal, new CilOperand.Index(5)), Call(CallDirect), Call(LoadAsync)]);
        // A request with nothing before it has no arguments before it either.
        var alone = Match((CilOperation.LoadFunction, new CilOperand.Entity(LoadAsync)), Call(CallDirect), Call(LoadAsync));

        Assert.Equal((null, default, "its body is not a delegate made at the call."), result);
        Assert.Equal((null, default, "its body is not a delegate made at the call."), alone);
    }

    private static (string? Piece, EntityKey Lambda, string? Reason) Match(params (CilOperation, CilOperand)[] code) =>
        Match(0, code);

    private static (string? Piece, EntityKey Lambda, string? Reason) Match(int trailing, (CilOperation, CilOperand)[] code)
    {
        var body = Body(code);
        return new SplitCallMatcher().Match(body, new IncomingBranches(body), body.Length - 1, Methods, FieldName, trailing);
    }

    private static ImmutableArray<CilInstruction> Body((CilOperation Operation, CilOperand Operand)[] instructions) =>
        [.. instructions.Select((instruction, index) => new CilInstruction(index, index + 1, instruction.Operation, instruction.Operand))];

    private static string? FieldName(CilOperand operand) =>
        operand is CilOperand.Entity { Key: var key } && Fields.TryGetValue(key, out var name) ? name : null;

    private static (CilOperation, CilOperand) Name(string name) => (CilOperation.LoadString, new CilOperand.UserString(name));

    private static (CilOperation, CilOperand) Call(EntityKey method) => (CilOperation.Call, new CilOperand.Entity(method));

    private static (CilOperation, CilOperand) Plain(CilOperation operation) => (operation, new CilOperand.None());

    private static MethodDefinitionModel Method(EntityKey key, string name, bool isStatic, CliValueKind returns,
        params CliValueKind[] parameters) =>
        new(key, Type, name, isStatic, new MethodSignatureModel(returns, [.. parameters]), 0);
}
