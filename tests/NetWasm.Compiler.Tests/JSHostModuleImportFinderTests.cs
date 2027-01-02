// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Interop;

namespace NetWasm.Compiler.Tests;

// What the finder answers where the program it reads does not say where a call's arguments come from: each such name
// or URL is not known, never a guess. JSHostModuleImportCompilationTests covers what C# programs reach.
public sealed class JSHostModuleImportFinderTests
{
    private static readonly AssemblyIdentity Assembly = new("Fixture");
    private static readonly AssemblyIdentity Interop = new("System.Runtime.InteropServices.JavaScript");
    private static readonly CliTypeIdentity Loader = CliTypeIdentity.Named(Assembly, "Fixture", "Loader", false);
    private static readonly MethodSignatureModel ImportSignature = new(CliValueKind.ManagedReference,
        [CliValueKind.ManagedReference, CliValueKind.ManagedReference, CliValueKind.ValueType]);
    private static readonly MethodInstanceModel Import = new(
        new(new(Interop, 0x06000001), new(Interop, 0x02000001), "ImportAsync", true, ImportSignature, 0),
        CliTypeIdentity.Named(Interop, "System.Runtime.InteropServices.JavaScript", "JSHost", false), [], ImportSignature);

    // A call whose caller has no body in the program: what it passes is not known.
    [Fact]
    public void ACallFromAMethodWithoutABodyIsNotKnown()
    {
        var missing = Method(0x06000010, "Missing", 0);

        var import = Assert.Single(Find([], [Site(missing, 4, Import)]));

        Assert.Equal(new HostInteropModuleImport(null, null, missing.CanonicalName), import);
    }

    // A wrapper the program reaches with no call to it (only an entry point, an export or dispatch reaches a method
    // that way, and those are not followed either), and one whose only call comes from a method without a body.
    [Fact]
    public void AWrapperWithoutAKnownCallerIsNotKnown()
    {
        var wrapper = Wrapper(0x06000011);
        var missing = Method(0x06000012, "Missing", 0);

        Assert.Equal([(null, null)], Pairs(Find([Body(wrapper, WrapperCode)], [Site(wrapper, 3, Import)])));
        Assert.Equal([(null, null)], Pairs(Find([Body(wrapper, WrapperCode)],
            [Site(wrapper, 3, Import), Site(missing, 2, wrapper)])));
    }

    // A wrapper whose address a caller takes is called from wherever that pointer goes, even where a direct call
    // passes constants.
    [Fact]
    public void AWrapperWhoseAddressIsTakenIsNotKnown()
    {
        var wrapper = Wrapper(0x06000013);
        var caller = Method(0x06000014, "Caller", 0);
        var callerBody = Body(caller,
            (CilOperation.LoadString, new CilOperand.UserString("a")),
            (CilOperation.LoadString, new CilOperand.UserString("./a.js")),
            (CilOperation.Call, new CilOperand.MethodInstance(wrapper)),
            (CilOperation.Pop, null),
            (CilOperation.LoadFunction, new CilOperand.MethodInstance(wrapper)),
            (CilOperation.Pop, null),
            (CilOperation.Return, null));

        var direct = Find([Body(wrapper, WrapperCode), callerBody], [Site(wrapper, 3, Import), Site(caller, 2, wrapper)]);
        var addressTaken = Find([Body(wrapper, WrapperCode), callerBody],
            [Site(wrapper, 3, Import), Site(caller, 2, wrapper), Site(caller, 4, wrapper, ManagedCallOperation.LoadFunction)]);

        Assert.Equal([("a", "./a.js")], Pairs(direct));
        Assert.Equal([(null, null)], Pairs(addressTaken));
    }

    // An exported wrapper, and the entry point, are called from outside too, so their callers do not say all they get. A
    // known-argument copy of either is reached only by the direct calls that pass its values, so they do.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnExportedWrappersCopyIsFollowed(bool entry)
    {
        var wrapper = Wrapper(0x06000015);
        var copy = wrapper with { KnownArguments = KnownArgumentSet.Of([new KnownArgument(1, KnownNull.Instance)]) };
        var caller = Method(0x06000016, "Caller", 0);
        (string?, string?)[] Exported(MethodInstanceModel target) => Pairs(Find(
            [Body(target, WrapperCode), Body(caller,
                (CilOperation.LoadString, new CilOperand.UserString("a")),
                (CilOperation.LoadNull, null),
                (CilOperation.Call, new CilOperand.MethodInstance(target)),
                (CilOperation.Pop, null),
                (CilOperation.Return, null))],
            [Site(target, 3, Import), Site(caller, 2, target)],
            entry ? [] : [new("load", wrapper.Definition.Key)],
            entry ? wrapper.Definition : null));

        Assert.Equal([(null, null)], Exported(wrapper));
        Assert.Equal([("a", null)], Exported(copy));
    }

    // A virtual wrapper is reached through dispatch as well, and one in the callable table through its pointer, so the
    // direct calls do not say all either gets; a library's direct call to a wrapper that is neither does.
    [Theory]
    [InlineData("Plain")]
    [InlineData("Virtual")]
    [InlineData("Callable")]
    public void AVirtualOrCallableWrapperIsNotKnown(string fact)
    {
        var wrapper = Wrapper(0x06000017);
        if (fact == "Virtual")
        {
            wrapper = wrapper with { Definition = wrapper.Definition with { IsVirtual = true } };
        }
        var caller = Method(0x06000018, "Caller", 0);
        var imports = Find(
            [Body(wrapper, WrapperCode), Body(caller,
                (CilOperation.LoadString, new CilOperand.UserString("a")),
                (CilOperation.LoadNull, null),
                (CilOperation.Call, new CilOperand.MethodInstance(wrapper)),
                (CilOperation.Pop, null),
                (CilOperation.Return, null))],
            [Site(wrapper, 3, Import), Site(caller, 2, wrapper)],
            callable: fact == "Callable" ? [wrapper] : []);

        Assert.Equal(fact == "Plain" ? [("a", null)] : [(null, null)], Pairs(imports));
    }

    // A constructor that passes its this: no constructor call pushes it, so nothing a caller passes is it.
    [Fact]
    public void AConstructorsThisIsNotKnown()
    {
        var signature = new MethodSignatureModel(CliValueKind.Void, [CliValueKind.ManagedReference]);
        var constructor = new MethodInstanceModel(
            new(new(Assembly, 0x06000015), new(Assembly, 0x02000001), ".ctor", false, signature, 1), Loader, [], signature);
        var caller = Method(0x06000016, "Caller", 0);
        ManagedMethodBody[] bodies =
        [
            Body(constructor,
                (CilOperation.LoadArgument, new CilOperand.Index(0)),
                (CilOperation.LoadArgument, new CilOperand.Index(1)),
                (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
                (CilOperation.Call, new CilOperand.MethodInstance(Import)),
                (CilOperation.Pop, null),
                (CilOperation.Return, null)),
            Body(caller,
                (CilOperation.LoadString, new CilOperand.UserString("./k.js")),
                (CilOperation.NewObject, new CilOperand.MethodInstance(constructor)),
                (CilOperation.Return, null)),
        ];

        var imports = Find(bodies, [Site(constructor, 3, Import), Site(caller, 1, constructor, ManagedCallOperation.Construct)]);

        Assert.Equal([(null, null)], Pairs(imports));
    }

    // A call site at an offset its caller's code does not have.
    [Fact]
    public void ACallOutsideItsCallersCodeIsNotKnown()
    {
        var caller = Method(0x06000017, "Caller", 0);
        var body = Body(caller, (CilOperation.LoadNull, null), (CilOperation.Return, null));

        var import = Assert.Single(Find([body], [Site(caller, 0x63, Import)]));

        Assert.Equal(new HostInteropModuleImport(null, null, "Fixture.Loader::Caller (IL_0063)"), import);
    }

    // A call the program records no site for: what it takes and leaves is not known, so neither is anything its block
    // pushed before it.
    [Fact]
    public void AnUnrecordedCallForgetsWhatItsBlockPushedBeforeIt()
    {
        var caller = Method(0x06000018, "Caller", 0);
        var body = Body(caller,
            (CilOperation.LoadString, new CilOperand.UserString("lost")),
            (CilOperation.Call, new CilOperand.MethodInstance(Method(0x06000019, "Unrecorded", 0))),
            (CilOperation.LoadString, new CilOperand.UserString("./kept.js")),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            (CilOperation.Call, new CilOperand.MethodInstance(Import)),
            (CilOperation.Return, null));

        Assert.Equal([(null, "./kept.js")], Pairs(Find([body], [Site(caller, 4, Import)])));
    }

    // An indirect call takes its arguments and the function pointer, and leaves its result, which is not known.
    [Fact]
    public void AnIndirectCallTakesItsArgumentsAndPointer()
    {
        var caller = Method(0x0600001a, "Caller", 0);
        var body = Body(caller,
            (CilOperation.LoadString, new CilOperand.UserString("named")),
            (CilOperation.LoadString, new CilOperand.UserString("./argument.js")),
            (CilOperation.LoadNull, null),
            (CilOperation.CallIndirect, new CilOperand.CallSite(
                new MethodSignatureModel(CliValueKind.ManagedReference, [CliValueKind.ManagedReference]))),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            (CilOperation.Call, new CilOperand.MethodInstance(Import)),
            (CilOperation.Return, null));

        Assert.Equal([("named", null)], Pairs(Find([body], [Site(caller, 5, Import)])));
    }

    // Wrapper(name, url) => JSHost.ImportAsync(name, url, default)
    private static readonly (CilOperation, CilOperand?)[] WrapperCode =
    [
        (CilOperation.LoadArgument, new CilOperand.Index(0)),
        (CilOperation.LoadArgument, new CilOperand.Index(1)),
        (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
        (CilOperation.Call, new CilOperand.MethodInstance(Import)),
        (CilOperation.Return, null),
    ];

    private static MethodInstanceModel Wrapper(int token) => Method(token, "Wrapper", 2);

    private static MethodInstanceModel Method(int token, string name, int parameters)
    {
        var signature = new MethodSignatureModel(CliValueKind.ManagedReference,
            [.. Enumerable.Repeat(CliValueKind.ManagedReference, parameters)]);
        return new(new(new(Assembly, token), new(Assembly, 0x02000001), name, true, signature, 1), Loader, [], signature);
    }

    private static ManagedMethodBody Body(MethodInstanceModel method, params (CilOperation Operation, CilOperand? Operand)[] code)
    {
        var body = new CilMethodBody(method.Definition, 8, [],
            [.. code.Select((instruction, offset) => new CilInstruction(
                offset, offset + 1, instruction.Operation, instruction.Operand ?? new CilOperand.None()))])
        {
            MethodInstance = method,
        };
        return new(method, new(new ControlFlowGraphBuilderFactory().Create().Build(body),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
    }

    private static ManagedCallSite Site(MethodInstanceModel caller, int offset, MethodInstanceModel target,
        ManagedCallOperation operation = ManagedCallOperation.Direct) =>
        new(new ManagedCallSiteKey(new ManagedMethodIdentity(caller.CanonicalName), offset), operation,
            new ManagedMethodIdentity(target.CanonicalName), target, null);

    // Only an edit of a method with one of these calls can change what the program imports.
    [Fact]
    public void TheMethodsWhoseCallsNameAModuleAreFound()
    {
        var wrapper = Wrapper(0x06000013);
        var caller = Method(0x06000014, "Caller", 0);
        var callerBody = Body(caller,
            (CilOperation.LoadString, new CilOperand.UserString("a")),
            (CilOperation.LoadString, new CilOperand.UserString("./a.js")),
            (CilOperation.Call, new CilOperand.MethodInstance(wrapper)),
            (CilOperation.Pop, null),
            (CilOperation.Call, new CilOperand.MethodInstance(caller)),
            (CilOperation.Return, null));

        var found = FindAll([Body(wrapper, WrapperCode), callerBody], [Site(wrapper, 3, Import), Site(caller, 2, wrapper), Site(caller, 4, caller)]);

        Assert.Equal(new[] { Import.CanonicalName, wrapper.CanonicalName }.Order(StringComparer.Ordinal), found.NamedByCallsOf);
        Assert.Same(JSHostModuleImports.None, FindAll([callerBody], [Site(caller, 2, wrapper)]));
    }

    [Fact]
    public void AProgramThatStartsFromTheLastCompilesHasTheModulesItFound()
    {
        var found = new JSHostModuleImports([new("a", "a.js", "caller")], ["wrapper"]);

        Assert.Same(found, new JSHostModuleImportFinder().Find(Pipeline.KeptPrograms.KeptProgramFixtures.Kept((Import, [])) with { ModuleImports = found }));
    }

    // A library: no entry point, exports or callable methods unless given.
    private static ImmutableArray<HostInteropModuleImport> Find(ManagedMethodBody[] bodies, ManagedCallSite[] sites,
        ImmutableArray<ProgramExport> exports = default, MethodDefinitionModel? entryPoint = null,
        MethodInstanceModel[]? callable = null) => FindAll(bodies, sites, exports, entryPoint, callable).Imports;

    private static JSHostModuleImports FindAll(ManagedMethodBody[] bodies, ManagedCallSite[] sites,
        ImmutableArray<ProgramExport> exports = default, MethodDefinitionModel? entryPoint = null,
        MethodInstanceModel[]? callable = null) =>
        new JSHostModuleImportFinder().Find(new ReachableProgram(entryPoint,
            bodies.ToImmutableDictionary(body => body.Method.Definition.Key).ToProgramDictionary(), [], [], [], [], [], [],
            ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, [])
        {
            ManagedCallSites = sites.ToImmutableDictionary(site => site.Key),
            Exports = exports.IsDefault ? [] : exports,
            CallableMethods = (callable ?? []).ToImmutableDictionary(static method => method.CanonicalName),
        });

    private static (string? Module, string? Url)[] Pairs(ImmutableArray<HostInteropModuleImport> imports) =>
        [.. imports.Select(import => (import.Module, import.Url))];
}
