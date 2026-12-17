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
    private static readonly EntityKey ClosureCache = new(Assembly, 0x04000006);
    private static readonly EntityKey OtherCache = new(Assembly, 0x04000007);
    private static readonly EntityKey Parent = new(Assembly, 0x04000008);
    private static readonly EntityKey Kept = new(Assembly, 0x04000009);
    private static readonly EntityKey Wrap = new(Assembly, 0x0600000b);
    private static readonly EntityKey Compose = new(Assembly, 0x0600000c);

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
        Method(Wrap, "Wrap", isStatic: true, CliValueKind.ManagedReference, CliValueKind.ManagedReference),
        Method(Compose, "Compose", isStatic: true, CliValueKind.ManagedReference, CliValueKind.ManagedReference,
            CliValueKind.ManagedReference),
    }.ToDictionary(method => method.Key);

    private static readonly Dictionary<EntityKey, string> Fields = new()
    {
        [Cache] = "<>9__0_0",
        [Singleton] = "<>9",
        [Saved] = "s_saved",
        [Field] = "_value",
        [ClosureCache] = "<>9__1",
        [OtherCache] = "<>9__2",
        [Parent] = "CS$<>8__locals1",
        [Kept] = "_kept",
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

    // C#'s cache of a lambda in a closure's field, written where the lambda is made in a nested lambda or a loop that
    // can run more than once while the closure lives: the closure (`this` in the nested lambda, a local in the loop's
    // method, or a nested closure's link to its parent), its <>9__N field, the guard, and the delegate spilled through a
    // local into the field.
    public static TheoryData<string, (CilOperation, CilOperand)[]> Closures => new()
    {
        { "this", [(CilOperation.LoadArgument, new CilOperand.Index(0))] },
        { "a local", [(CilOperation.LoadLocal, new CilOperand.Index(0))] },
        { "a parent closure", [(CilOperation.LoadArgument, new CilOperand.Index(0)), (CilOperation.LoadField, new CilOperand.Entity(Parent))] },
    };

    [Theory]
    [MemberData(nameof(Closures))]
    public void ReadsALambdaThatCSharpCachesInAClosureField(string closure, (CilOperation, CilOperand)[] load)
    {
        Assert.NotEmpty(closure);

        Assert.Equal(("reports", Lambda, (string?)null), Match([Name("reports"), .. ClosureCached(load, 1), Call(LoadAsync)]));
        // A forwarder's argument after the body: the guard's branch lands on it.
        Assert.Equal(("reports", Lambda, (string?)null), Match(trailing: 1,
            [Name("reports"), .. ClosureCached(load, 1), (CilOperation.LoadInt32, new CilOperand.ConstantI4(7)), Call(LoadAsync)]));
    }

    [Fact]
    public void AClosureCachedLambdaFollowsTheOtherRules()
    {
        var load = new[] { (CilOperation.LoadArgument, (CilOperand)new CilOperand.Index(0)) };
        var named = Match([(CilOperation.LoadLocal, new CilOperand.Index(1)), .. ClosureCached(load, 1), Call(LoadAsync)]);
        // `LoadAsync("reports", s_saved = () => ...)` in a nested lambda: C#'s cache, then the program's own store.
        var saved = Match([
            Name("reports"), .. ClosureCached(load, 1),
            Plain(CilOperation.Duplicate), (CilOperation.StoreStaticField, new CilOperand.Entity(Saved)),
            Call(LoadAsync)]);

        Assert.Equal((null, default, "its piece name is not a constant string."), named);
        Assert.Equal((null, default, "its body's delegate is also stored in a field, so it can run without the piece."), saved);
    }

    // Code that only looks like C#'s cache keeps the delegate in a field the matcher cannot vouch for: the program could
    // read it and call it before the piece loads.
    public static TheoryData<string, Func<(CilOperation, CilOperand)[], (CilOperation, CilOperand)[]>> NotTheCache => new()
    {
        { "a field not named as C#'s cache", code => Replace(code, 12, (CilOperation.StoreField, new CilOperand.Entity(Kept))) },
        { "a guard that reads another field", code => Replace(code, 2, (CilOperation.LoadField, new CilOperand.Entity(OtherCache))) },
        { "a guard on another closure", code => Replace(code, 1, (CilOperation.LoadLocal, new CilOperand.Index(4))) },
        { "a delegate on another closure", code => Replace(code, 7, (CilOperation.LoadLocal, new CilOperand.Index(4))) },
        { "a delegate on the parent closure", code => [.. code[..8], (CilOperation.LoadField, new CilOperand.Entity(Parent)), .. code[8..]] },
        { "a field stored on another closure", code => Replace(code, 6, (CilOperation.LoadLocal, new CilOperand.Index(4))) },
        { "a guard that branches elsewhere", code => Replace(code, 4, (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(13))) },
        { "no pop", code => Replace(code, 5, Plain(CilOperation.Nop)) },
        { "no dup in the guard", code => Replace(code, 3, Plain(CilOperation.Nop)) },
        { "no guard", code => [code[0], .. code[6..]] },
        { "a guard on a value that is not a closure", code => Replace(code, 1, Call(Twice)) },
        { "code between the delegate and the cache's store", code => [.. code[..10], Plain(CilOperation.Nop), .. code[10..]] },
    };

    [Theory]
    [MemberData(nameof(NotTheCache))]
    public void ADelegateStoredInAFieldOutsideCSharpsCacheIsNotSplit(
        string change, Func<(CilOperation, CilOperand)[], (CilOperation, CilOperand)[]> edit)
    {
        Assert.NotEmpty(change);
        var load = new[] { (CilOperation.LoadArgument, (CilOperand)new CilOperand.Index(0)) };

        var result = Match(edit([Name("reports"), .. ClosureCached(load, 1), Call(LoadAsync)]));

        Assert.Equal((null, default, "its body's delegate is also stored in a field, so it can run without the piece."), result);
    }

    // `LoadAsync("reports", holder._kept = () => ...)`: the program's own field, through a spill local.
    [Fact]
    public void ADelegateStoredInAnObjectsFieldIsNotSplit()
    {
        var result = Match([
            Name("reports"),
            (CilOperation.LoadLocal, new CilOperand.Index(2)), .. ClosureBody,
            Plain(CilOperation.Duplicate), (CilOperation.StoreLocal, new CilOperand.Index(1)),
            (CilOperation.StoreField, new CilOperand.Entity(Kept)), (CilOperation.LoadLocal, new CilOperand.Index(1)),
            Call(LoadAsync)]);

        Assert.Equal((null, default, "its body's delegate is also stored in a field, so it can run without the piece."), result);
    }

    // A delegate the call makes is not a library handing on a body, even with a name that is not a constant: when it
    // reaches the argument in a form the matcher does not split, the build says why.
    [Fact]
    public void ALambdaMadeAtTheCallIsNeverPassedOverInSilence()
    {
        var name = (CilOperation.LoadArgument, (CilOperand)new CilOperand.Index(0));
        // LoadAsync(name, local = () => ...)
        var local = Match([
            name, .. ClosureBody, Plain(CilOperation.Duplicate), (CilOperation.StoreLocal, new CilOperand.Index(1)),
            Call(LoadAsync)]);
        // The issue's shape where the cache's guard is not C#'s: the body reads back as the spill local alone.
        var spilled = Match([
            name, (CilOperation.LoadArgument, new CilOperand.Index(1)), .. ClosureBody,
            Plain(CilOperation.Duplicate), (CilOperation.StoreLocal, new CilOperand.Index(1)),
            (CilOperation.StoreField, new CilOperand.Entity(Kept)), (CilOperation.LoadLocal, new CilOperand.Index(1)),
            Call(LoadAsync)]);
        // A body read back as a local right after a store: its code began before the store.
        var afterStore = Match([
            name, .. ClosureBody, (CilOperation.StoreLocal, new CilOperand.Index(1)),
            (CilOperation.LoadLocal, new CilOperand.Index(1)), Call(LoadAsync)]);
        // The same with a delegate over a virtual method, whose ldvirtftn takes a copy of the object.
        var virtualAfterStore = Match([
            name, (CilOperation.LoadArgument, new CilOperand.Index(2)), Plain(CilOperation.Duplicate),
            (CilOperation.LoadVirtualFunction, new CilOperand.Entity(Work)),
            (CilOperation.NewObject, new CilOperand.Entity(DelegateConstructor)),
            (CilOperation.StoreLocal, new CilOperand.Index(1)), (CilOperation.LoadLocal, new CilOperand.Index(1)),
            Call(LoadAsync)]);

        Assert.Equal((null, default, "its body is not a delegate made at the call."), local);
        Assert.Equal((null, default, "its body's delegate is also stored in a field, so it can run without the piece."), spilled);
        Assert.Equal((null, default, "its body is not a delegate made at the call."), afterStore);
        Assert.Equal((null, default, "its body is not a delegate made at the call."), virtualAfterStore);
    }

    // A library hands on what it holds: a name and a body from its fields, a body after a name it computes, and a body
    // it passes through a call of its own or also stores, whatever that code makes for its other arguments.
    [Fact]
    public void ALibraryPassingOnValuesItHoldsIsNotACallToSplit()
    {
        var name = (CilOperation.LoadArgument, (CilOperand)new CilOperand.Index(0));
        var body = (CilOperation.LoadArgument, (CilOperand)new CilOperand.Index(1));
        // LoadAsync(name, Wrap(() => ...))
        var wrapped = Match([name, .. ClosureBody, Call(Wrap), Call(LoadAsync)]);
        // LoadAsync(name, Compose(body, x => x)), the lambda in C#'s static cache.
        var composed = Match([name, body, .. StaticCached(2), Call(Compose), Call(LoadAsync)]);
        // LoadAsync(name, Compose(body, () => captured)) in a nested lambda, the lambda in C#'s closure cache.
        var composedInAClosure = Match([
            name, body, .. ClosureCached([(CilOperation.LoadArgument, new CilOperand.Index(2))], 2), Call(Compose),
            Call(LoadAsync)]);
        // LoadAsync(name, _kept = body)
        var keptInAField = Match([
            name, (CilOperation.LoadArgument, new CilOperand.Index(2)), body, Plain(CilOperation.Duplicate),
            (CilOperation.StoreLocal, new CilOperand.Index(1)), (CilOperation.StoreField, new CilOperand.Entity(Kept)),
            (CilOperation.LoadLocal, new CilOperand.Index(1)), Call(LoadAsync)]);
        // LoadAsync(name, s_saved = body)
        var keptInAStaticField = Match([
            name, body, Plain(CilOperation.Duplicate), (CilOperation.StoreStaticField, new CilOperand.Entity(Saved)),
            Call(LoadAsync)]);

        var fields = Match(
            (CilOperation.LoadArgument, new CilOperand.Index(0)), (CilOperation.LoadField, new CilOperand.Entity(Field)),
            (CilOperation.LoadArgument, new CilOperand.Index(0)), (CilOperation.LoadField, new CilOperand.Entity(Kept)),
            Call(LoadAsync));
        var computed = Match(
            (CilOperation.LoadLocal, new CilOperand.Index(3)), Call(Twice),
            (CilOperation.LoadArgument, new CilOperand.Index(1)),
            Call(LoadAsync));

        Assert.Equal((null, default, null), fields);
        Assert.Equal((null, default, null), computed);
        Assert.Equal((null, default, null), wrapped);
        Assert.Equal((null, default, null), composed);
        Assert.Equal((null, default, null), composedInAClosure);
        Assert.Equal((null, default, null), keptInAField);
        Assert.Equal((null, default, null), keptInAStaticField);
    }

    // A constant name asks for a split, so a body handed on after one says why it is not split, as a local does.
    [Fact]
    public void ABodyHandedOnAfterAConstantNameSaysWhyItIsNotSplit()
    {
        var body = (CilOperation.LoadArgument, (CilOperand)new CilOperand.Index(1));
        var keptInAField = Match([
            Name("reports"), (CilOperation.LoadArgument, new CilOperand.Index(2)), body, Plain(CilOperation.Duplicate),
            (CilOperation.StoreLocal, new CilOperand.Index(1)), (CilOperation.StoreField, new CilOperand.Entity(Kept)),
            (CilOperation.LoadLocal, new CilOperand.Index(1)), Call(LoadAsync)]);
        var keptInAStaticField = Match([
            Name("reports"), body, Plain(CilOperation.Duplicate),
            (CilOperation.StoreStaticField, new CilOperand.Entity(Saved)), Call(LoadAsync)]);
        var composed = Match([Name("reports"), body, .. StaticCached(2), Call(Compose), Call(LoadAsync)]);

        Assert.Equal((null, default, "its body is not a delegate made at the call."), keptInAField);
        Assert.Equal((null, default, "its body is not a delegate made at the call."), keptInAStaticField);
        Assert.Equal((null, default, "its body is not a delegate made at the call."), composed);
    }

    // Code before the body that only looks like C#'s cache of a delegate is not read as one value, so the call is not
    // taken for a hand-on: the build says why it does not split.
    public static TheoryData<string, Func<(CilOperation, CilOperand)[], (CilOperation, CilOperand)[]>> NearCaches => new()
    {
        { "a guard landing elsewhere", code => Replace(code, 4, (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(9))) },
        { "another field stored", code => Replace(code, 10, (CilOperation.StoreStaticField, new CilOperand.Entity(Saved))) },
        { "no dup before the store", code => Replace(code, 9, Plain(CilOperation.Nop)) },
        { "no delegate made", code => Replace(code, 8, Plain(CilOperation.Nop)) },
        { "no ldftn", code => Replace(code, 7, Plain(CilOperation.Nop)) },
        { "no singleton", code => Replace(code, 6, Plain(CilOperation.Nop)) },
        { "no pop", code => Replace(code, 5, Plain(CilOperation.Nop)) },
        { "no guard", code => Replace(code, 4, Plain(CilOperation.Nop)) },
        { "no dup in the guard", code => Replace(code, 3, Plain(CilOperation.Nop)) },
        { "no cache read", code => Replace(code, 2, Plain(CilOperation.Nop)) },
        { "too short", code => [.. code[..2], .. code[7..]] },
    };

    [Theory]
    [MemberData(nameof(NearCaches))]
    public void CodeThatOnlyLooksLikeACacheIsNoHandOn(string change,
        Func<(CilOperation, CilOperand)[], (CilOperation, CilOperand)[]> alter)
    {
        Assert.NotEmpty(change);
        var code = alter([
            (CilOperation.LoadArgument, new CilOperand.Index(0)), (CilOperation.LoadArgument, new CilOperand.Index(1)),
            .. StaticCached(2), Call(Compose), Call(LoadAsync)]);

        Assert.Equal((null, default, "its body is not a delegate made at the call."), Match(code));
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

    // A lambda C# caches in a closure's field and an await the runtime-async lowering turned into a request: the
    // guard's branch lands on the request's first instruction, which took the call's place.
    [Fact]
    public void ReadsAClosureCachedLambdaBeforeARuntimeAsyncRequest()
    {
        var cached = ClosureCached([(CilOperation.LoadLocal, new CilOperand.Index(0))], 1);
        var request = cached.Length + 1;
        var direct = Match([
            Name("reports"), .. cached,
            (CilOperation.LoadFunction, new CilOperand.Entity(LoadAsync)), Call(CallDirect),
            Call(LoadAsync)]);
        var virtualRequest = Match([Name("reports"), .. cached, Call(CallDirectVirtual), Call(LoadAsync)]);
        var separate = Match([
            Name("reports"), .. cached,
            Call(ContextsMayChange),
            (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(request + 5)),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Call(Twice),
            (CilOperation.Branch, new CilOperand.BranchTarget(request + 7)),
            (CilOperation.LoadFunction, new CilOperand.Entity(LoadAsync)), Call(CallDirect),
            Call(LoadAsync)]);

        Assert.Equal(("reports", Lambda, (string?)null), direct);
        Assert.Equal(("reports", Lambda, (string?)null), virtualRequest);
        Assert.Equal(("reports", Lambda, (string?)null), separate);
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

    // C#'s cache of a static lambda, starting at instruction `after`, its guard landing right after it.
    private static (CilOperation, CilOperand)[] StaticCached(int after) =>
    [
        (CilOperation.LoadStaticField, new CilOperand.Entity(Cache)),
        Plain(CilOperation.Duplicate),
        (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(after + 9)),
        Plain(CilOperation.Pop),
        (CilOperation.LoadStaticField, new CilOperand.Entity(Singleton)),
        (CilOperation.LoadFunction, new CilOperand.Entity(Lambda)),
        (CilOperation.NewObject, new CilOperand.Entity(DelegateConstructor)),
        Plain(CilOperation.Duplicate),
        (CilOperation.StoreStaticField, new CilOperand.Entity(Cache)),
    ];

    // C#'s cache of a lambda in a closure's field, with the closure loaded by `load` and the guard's branch landing on
    // the instruction right after the body, for a body that starts at instruction `after`.
    private static (CilOperation, CilOperand)[] ClosureCached((CilOperation, CilOperand)[] load, int after)
    {
        var length = 3 * load.Length + 10;
        return
        [
            .. load,
            (CilOperation.LoadField, new CilOperand.Entity(ClosureCache)),
            Plain(CilOperation.Duplicate),
            (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(length + after)),
            Plain(CilOperation.Pop),
            .. load,
            .. load,
            (CilOperation.LoadFunction, new CilOperand.Entity(Lambda)),
            (CilOperation.NewObject, new CilOperand.Entity(DelegateConstructor)),
            Plain(CilOperation.Duplicate),
            (CilOperation.StoreLocal, new CilOperand.Index(9)),
            (CilOperation.StoreField, new CilOperand.Entity(ClosureCache)),
            (CilOperation.LoadLocal, new CilOperand.Index(9)),
        ];
    }

    private static (CilOperation, CilOperand)[] Replace((CilOperation, CilOperand)[] code, int index,
        (CilOperation, CilOperand) instruction)
    {
        var copy = code.ToArray();
        copy[index] = instruction;
        return copy;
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
