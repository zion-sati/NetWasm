// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

// What a unit's queries of the module target are named by and answered with.
public sealed class UnitTargetQueryTests
{
    private static readonly AssemblyIdentity App = new("App");
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(App, "", "Owner", isValueType: false);
    private static readonly CliTypeIdentity Integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    private static readonly CliTypeIdentity Long = CliTypeIdentity.FromStackKind(CliValueKind.I8);

    [Fact]
    public void AFunctionAddressIsNamedByItsDefinitionOrItsConstructedName()
    {
        var constructed = Method(arguments: Integer);

        Assert.Equal("d:App:0x06000001", UnitTargetKeys.FunctionAddress(Method()));
        Assert.Equal("c:" + constructed.CanonicalName, UnitTargetKeys.FunctionAddress(constructed));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("App.Owner::Run<int>")]
    public void AnExceptionGroupsKeyReadsBack(string? instance)
    {
        var key = new StructuredExceptionGroupKey(new EntityKey(App, 0x06000001), instance, new(3));

        Assert.True(UnitTargetKeys.TryParseExceptionGroup(UnitTargetKeys.ExceptionGroup(key), out var read));
        Assert.Equal(key, read);
    }

    [Theory]
    [InlineData("App:0x06000001")]
    [InlineData("App\u001F\u001F3")]
    [InlineData("App:0xmethod\u001F\u001F3")]
    [InlineData("App:0x06000001\u001F\u001Fthird")]
    public void ATextThatNamesNoExceptionGroupIsRefused(string text)
    {
        Assert.False(UnitTargetKeys.TryParseExceptionGroup(text, out var read));
        Assert.Equal(default, read);
    }

    // Every part of the callable methods is part of their answer, and the order they were added in is not.
    [Fact]
    public void CallableMethodsAnswerWithEachMethodsNameAndSignature()
    {
        var plain = Method();
        var answer = Answer(("run", plain));

        Assert.Equal(answer, Answer(("run", Method())));
        Assert.Equal(Answer(("a", plain), ("b", Method(arguments: Integer))), Answer(("b", Method(arguments: Integer)), ("a", plain)));
        MethodInstanceModel[] others = [Method(arguments: Integer), Method(isStatic: false), Method(result: Long),
            Method(parameters: [Integer]), Method(parameters: [Long])];
        UnitFingerprint[] answers = [answer, Answer(), Answer(("other", plain)), .. others.Select(method => Answer(("run", method)))];
        Assert.Equal(answers.Length, answers.Distinct().Count());
    }

    [Fact]
    public void AMissingFunctionAddressAnswersApartFromEveryIndex()
    {
        Assert.Equal(UnitTargetAnswers.FunctionAddress(false, 4), UnitTargetAnswers.FunctionAddress(false, 5));
        Assert.NotEqual(UnitTargetAnswers.FunctionAddress(true, 4), UnitTargetAnswers.FunctionAddress(true, 5));
        Assert.NotEqual(UnitTargetAnswers.FunctionAddress(false, -1), UnitTargetAnswers.FunctionAddress(true, -1));
    }

    // Only an index written as a value is recorded: a call's operand is rebound by its symbol.
    [Fact]
    public void OnlyAFunctionsAddressIsRecorded()
    {
        var log = new UnitDependencyLog();
        var resolver = UnitTargetViews.Recording(new Indices(), log);
        var method = Method();

        log.Begin();
        Assert.Equal([1, 2, 3, 4], [resolver.Resolve(method.Definition.Key), resolver.Resolve("run"), resolver.Resolve(method),
            resolver.Resolve(new InteropImportKey(method.Definition.Key))]);
        Assert.Empty(log.End());

        log.Begin();
        Assert.Equal(5, resolver.Resolve(new FunctionAddress(method)));
        var recorded = Assert.Single(log.End());
        Assert.Equal((UnitQueryKind.FunctionAddress, "d:App:0x06000001", UnitTargetAnswers.FunctionAddress(true, 5)),
            (recorded.Kind, recorded.Key, recorded.Answer));
    }

    [Fact]
    public void ARecordedTargetNamesItsTypeTestsMethodIdsAndWholeReads()
    {
        var method = Method();
        var test = new TypeTestSiteModel("App.Owner::Run", 7, Owner, [Owner]);
        var callable = new Dictionary<string, MethodInstanceModel> { ["run"] = method };
        var target = EmitterTestSupport.CreateInstructionModuleTarget() with
        {
            TypeTestSites = Lookups.Of(new Dictionary<string, TypeTestSiteModel> { [test.Key] = test }),
            CallableMethods = Lookups.Whole<IReadOnlyDictionary<string, MethodInstanceModel>>(callable),
            DelegateTypes = Lookups.Whole<IReadOnlyList<CliTypeIdentity>>([Owner]),
            StackTraceLookups = StackTraceMethodLookups.Of(StackTraceMethodPlan.Disabled with
            {
                DirectMethodIds = ImmutableDictionary<EntityKey, int>.Empty.Add(method.Definition.Key, 9),
                ConstructedMethodIds = ImmutableDictionary<string, int>.Empty.Add("constructed", 10),
            }),
        };
        var log = new UnitDependencyLog();

        log.Begin();
        var view = UnitTargetViews.Recording(target, log);
        Assert.True(view.TypeTestSites.TryGetValue(test.Key, out var site));
        Assert.True(view.StackTraceLookups.DirectMethodIds.TryGetValue(method.Definition.Key, out var direct));
        Assert.True(view.StackTraceLookups.ConstructedMethodIds.TryGetValue("constructed", out var constructed));
        Assert.Same(callable, view.CallableMethods.Read());
        Assert.Equal([Owner], view.DelegateTypes.Read());
        var recorded = log.End().ToDictionary(dependency => (dependency.Kind, dependency.Key), dependency => dependency.Answer);

        Assert.Equal((test, 9, 10), (site, direct, constructed));
        Assert.Contains((UnitQueryKind.TypeTestSite, test.Key), recorded.Keys);
        Assert.Contains((UnitQueryKind.StackTraceDirectMethodId, "App:0x06000001"), recorded.Keys);
        Assert.Contains((UnitQueryKind.StackTraceConstructedMethodId, "constructed"), recorded.Keys);
        Assert.Contains(UnitTargetAnswers.CallableMethods(callable), recorded.Values);
        Assert.Contains(UnitTargetAnswers.DelegateTypes([Owner]), recorded.Values);
    }

    [Fact]
    public void AUnitsInputsNeedTheirBodiesPolicyAndAssemblyShapes()
    {
        var bodies = FrozenDictionary<string, ManagedMethodBody>.Empty;
        var shapes = FrozenDictionary<string, UnitFingerprint>.Empty;

        Assert.Equal("bodies", Assert.Throws<ArgumentNullException>(() => new CompiledUnitInputs(null!, "", shapes)).ParamName);
        Assert.Equal("policy", Assert.Throws<ArgumentNullException>(() => new CompiledUnitInputs(bodies, null!, shapes)).ParamName);
        Assert.Equal("assemblyShapes", Assert.Throws<ArgumentNullException>(() => new CompiledUnitInputs(bodies, "", null!)).ParamName);
    }

    private static UnitFingerprint Answer(params (string Key, MethodInstanceModel Method)[] methods) =>
        UnitTargetAnswers.CallableMethods(methods.ToDictionary(entry => entry.Key, entry => entry.Method));

    private static MethodInstanceModel Method(CliTypeIdentity? arguments = null, bool isStatic = true, CliTypeIdentity? result = null,
        params CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(result ?? Integer, [.. parameters]);
        var definition = new MethodDefinitionModel(new EntityKey(App, 0x06000001), new EntityKey(App, 0x02000001), "Run", isStatic, signature, 0);
        return new(definition, Owner, arguments is null ? [] : [arguments], signature);
    }

    private sealed class Indices : IFunctionIndexResolver
    {
        public OptionalFunctionIndex ManagedThrowFunction => throw new NotSupportedException();
        public int Resolve(EntityKey method) => 1;
        public int Resolve(string method) => 2;
        public int Resolve(MethodInstanceModel method) => 3;
        public int Resolve(InteropImportKey import) => 4;
        public int Resolve(FunctionAddress address) => 5;
    }
}
