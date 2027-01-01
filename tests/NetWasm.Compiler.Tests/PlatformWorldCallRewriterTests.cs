// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

public sealed class PlatformWorldCallRewriterTests
{
    private static readonly AssemblyIdentity Assembly = new("CoreLib");
    private static readonly EntityKey CallerType = Key(0x02000001);
    private static readonly EntityKey PlatformWorldType = Key(0x02000002);
    private static readonly EntityKey OtherType = Key(0x02000003);
    private static readonly EntityKey NetWasmHostType = Key(0x02000004);
    private static readonly MethodDefinitionModel Caller = new(
        Key(0x06000001),
        CallerType,
        "ComposeSchedulers",
        IsStatic: true,
        MethodSignatureModel.Create(CliValueKind.Void),
        1);

    [Theory]
    [InlineData("ImportsEventLoop", true, false, false, 1)]
    [InlineData("ImportsEventLoop", false, true, true, 0)]
    [InlineData("ImportsMonotonicClock", false, true, false, 1)]
    [InlineData("ImportsMonotonicClock", true, false, true, 0)]
    [InlineData("HasSynchronousExports", false, false, true, 1)]
    [InlineData("HasSynchronousExports", true, true, false, 0)]
    public void ReplacesEachSwitchWithTheWorldValue(
        string name, bool eventLoop, bool clock, bool synchronousExports, int expected)
    {
        var body = Body(CilOperation.Call);

        var rewritten = new PlatformWorldCallRewriter(
            new FixedMethodResolver(Switch(name)),
            new Symbols(),
            PlatformWorldCapabilities.Of(eventLoop, clock, synchronousExports)).Rewrite(body);

        Assert.Equal(CilOperation.LoadInt32, rewritten.Instructions[0].Operation);
        Assert.Equal(expected, Assert.IsType<CilOperand.ConstantI4>(rewritten.Instructions[0].Operand).Value);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void ReplacesTheHostEventLoopSwitchWithWhetherAJavaScriptHostRunsTheModule(bool host, int expected)
    {
        var rewritten = new PlatformWorldCallRewriter(
            new FixedMethodResolver(Switch("HasHostEventLoop")),
            new Symbols(),
            PlatformWorldCapabilities.Of(true, true, true) with { HostEventLoop = host }).Rewrite(Body(CilOperation.Call));

        Assert.Equal(expected, Assert.IsType<CilOperand.ConstantI4>(rewritten.Instructions[0].Operand).Value);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void ReplacesTheHostFilesSwitchWithWhetherTheyCanComeLater(bool later, int expected)
    {
        var rewritten = new PlatformWorldCallRewriter(
            new FixedMethodResolver(Switch("HostFilesCanComeLater")),
            new Symbols(),
            PlatformWorldCapabilities.Of(true, true, true) with { HostFilesCanComeLater = later }).Rewrite(Body(CilOperation.Call));

        Assert.Equal(expected, Assert.IsType<CilOperand.ConstantI4>(rewritten.Instructions[0].Operand).Value);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void ReplacesTheHostOutputSwitchWithWhetherTheHostTakesIt(bool takes, int expected)
    {
        var rewritten = new PlatformWorldCallRewriter(
            new FixedMethodResolver(Switch("HostTakesOutput")),
            new Symbols(),
            PlatformWorldCapabilities.Of(true, true, true) with { HostTakesOutput = takes }).Rewrite(Body(CilOperation.Call));

        Assert.Equal(expected, Assert.IsType<CilOperand.ConstantI4>(rewritten.Instructions[0].Operand).Value);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void ReplacesTheHostSymbolsSwitchWithWhetherTheHostGivesThem(bool gives, int expected)
    {
        var rewritten = new PlatformWorldCallRewriter(
            new FixedMethodResolver(Switch("HostGivesSymbols")),
            new Symbols(),
            PlatformWorldCapabilities.Of(true, true, true) with { HostGivesSymbols = gives }).Rewrite(Body(CilOperation.Call));

        Assert.Equal(expected, Assert.IsType<CilOperand.ConstantI4>(rewritten.Instructions[0].Operand).Value);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void ReplacesTheWasiSwitchWithWhetherTheProgramHasWasi(bool wasi, int expected)
    {
        var rewritten = new PlatformWorldCallRewriter(
            new FixedMethodResolver(Switch("ProvidesWasi")),
            new Symbols(),
            PlatformWorldCapabilities.Of(true, true, true) with { Wasi = wasi }).Rewrite(Body(CilOperation.Call));

        Assert.Equal(expected, Assert.IsType<CilOperand.ConstantI4>(rewritten.Instructions[0].Operand).Value);
        Assert.True(PlatformWorldCapabilities.Of(false, false, false).Wasi);
    }

    // NetWasmHost.IsJavaScriptHost, behind OperatingSystem.IsBrowser and IsWasi, is whether a
    // JavaScript host runs the program.
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void ReplacesTheJavaScriptHostSwitchWithTheCompiledHost(bool host, int expected)
    {
        var target = Switch("get_IsJavaScriptHost") with
        {
            Definition = Switch("get_IsJavaScriptHost").Definition with { DeclaringType = NetWasmHostType },
        };
        var rewritten = new PlatformWorldCallRewriter(
            new FixedMethodResolver(target),
            new Symbols(),
            PlatformWorldCapabilities.Of(true, true, true) with { JavaScriptHost = host }).Rewrite(Body(CilOperation.Call));

        Assert.Equal(expected, Assert.IsType<CilOperand.ConstantI4>(rewritten.Instructions[0].Operand).Value);
        var other = target with { Definition = target.Definition with { Name = "get_Other" } };
        var body = Body(CilOperation.Call);
        Assert.Same(body, new PlatformWorldCallRewriter(new FixedMethodResolver(other), new Symbols(),
            PlatformWorldCapabilities.Of(true, true, true)).Rewrite(body));
    }

    // The compiled target and host come from the compile, not the contract.
    [Fact]
    public void FromCarriesTheTargetAndHost()
    {
        var world = PlatformWorldCapabilities.From(Contract(), 8, javaScriptHost: true);

        Assert.Equal(8, world.NativeIntegerSize);
        Assert.True(world.JavaScriptHost);
        Assert.Equal(4, PlatformWorldCapabilities.From(Contract(), 4, javaScriptHost: false).NativeIntegerSize);
        Assert.Throws<ArgumentOutOfRangeException>(() => PlatformWorldCapabilities.From(Contract(), 2, javaScriptHost: false));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void ReplacesTheProcessExitSwitchWithWhetherTheWorldImportsExit(bool processExit, int expected)
    {
        var rewritten = new PlatformWorldCallRewriter(
            new FixedMethodResolver(Switch("ImportsProcessExit")),
            new Symbols(),
            PlatformWorldCapabilities.Of(true, true, true) with { ProcessExit = processExit }).Rewrite(Body(CilOperation.Call));

        Assert.Equal(expected, Assert.IsType<CilOperand.ConstantI4>(rewritten.Instructions[0].Operand).Value);
        Assert.False(PlatformWorldCapabilities.Of(true, true, true).ProcessExit);
    }

    [Fact]
    public void RejectsNullBody()
    {
        Assert.Throws<ArgumentNullException>(() => Rewriter(Switch(), eventLoop: true).Rewrite(null!));
    }

    [Fact]
    public void LeavesUnresolvedCallUnchanged()
    {
        var body = Body(CilOperation.Call);

        Assert.Same(body, Rewriter(null, eventLoop: true).Rewrite(body));
    }

    [Fact]
    public void LeavesVirtualCallUnchanged()
    {
        var body = Body(CilOperation.CallVirtual);

        Assert.Same(body, Rewriter(Switch(), eventLoop: true).Rewrite(body));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void LeavesOtherMethodsUnchanged(int variant)
    {
        var target = Switch() with
        {
            Definition = variant switch
            {
                0 => Switch().Definition with { DeclaringType = OtherType },
                1 => Switch().Definition with { Name = "OtherSwitch" },
                _ => Switch().Definition with { IsStatic = false },
            },
        };
        var body = Body(CilOperation.Call);

        Assert.Same(body, Rewriter(target, eventLoop: true).Rewrite(body));
    }

    // Every component has an event loop on the Component Model's waitable sets; a core module
    // has none. Delays need the monotonic clock's wait-for: a world declaring the clock has it,
    // even when no reachable code binds its now.
    [Fact]
    public void EveryComponentHasAnEventLoopAndDelaysNeedTheClock()
    {
        var now = Import("now", "wasi:clocks/monotonic-clock@0.3.2");
        Assert.Equal(PlatformWorldCapabilities.Of(false, false, false), PlatformWorldCapabilities.None);
        Assert.Equal(PlatformWorldCapabilities.Of(false, false, false),
            PlatformWorldCapabilities.From(ComponentBoundaryContract.Empty, 4, false));
        Assert.Equal(PlatformWorldCapabilities.Of(false, false, false),
            PlatformWorldCapabilities.From(ComponentBoundaryContract.Empty with { Imports = [now] }, 4, false));
        Assert.Equal(PlatformWorldCapabilities.Of(true, false, false), PlatformWorldCapabilities.From(Contract(), 4, false));
        Assert.Equal(PlatformWorldCapabilities.Of(true, true, false),
            PlatformWorldCapabilities.From(Contract(now with { HasManagedBinding = false }), 4, false));
        Assert.Equal(PlatformWorldCapabilities.Of(true, false, false), PlatformWorldCapabilities.From(
            Contract(Import("now", "wasi:clocks/monotonic-clock@0.2.11")), 4, false));
        Assert.Equal(PlatformWorldCapabilities.Of(true, false, false), PlatformWorldCapabilities.From(
            Contract(Import("wait-for", "wasi:clocks/monotonic-clock@0.3.2")), 4, false));
        Assert.Throws<ArgumentNullException>(() => PlatformWorldCapabilities.From(null!, 4, false));
    }

    // A component ends its process with a non-zero code through wasi:cli/exit's exit-with-code
    // when its world imports the interface, whether or not reachable code binds it.
    [Fact]
    public void AProcessExitsWithItsCodeWhenTheWorldImportsExit()
    {
        var exitWithCode = Import("exit-with-code", "wasi:cli/exit@0.3.2");
        Assert.False(PlatformWorldCapabilities.From(Contract(), 4, false).ProcessExit);
        Assert.False(PlatformWorldCapabilities.From(
            ComponentBoundaryContract.Empty with { Imports = [exitWithCode] }, 4, false).ProcessExit);
        Assert.True(PlatformWorldCapabilities.From(
            Contract(exitWithCode with { HasManagedBinding = false }), 4, false).ProcessExit);
        Assert.False(PlatformWorldCapabilities.From(
            Contract(Import("exit", "wasi:cli/exit@0.3.2")), 4, false).ProcessExit);
        Assert.False(PlatformWorldCapabilities.From(
            Contract(Import("exit-with-code", "wasi:cli/exit@0.2.11")), 4, false).ProcessExit);
    }

    // A synchronous export or an exported resource's destructor is where a blocking wait must
    // throw; an async func's export is not in the contract, and a resource's other exports are
    // the component's own built-ins.
    [Fact]
    public void SynchronousExportsAreTheContractsFunctionsAndDestructors()
    {
        static PlatformWorldCapabilities With(CanonicalAbiFunctionKind kind) =>
            PlatformWorldCapabilities.From(Contract() with
            {
                Exports = [Import("run", "example:test/api@1.0.0") with { Kind = kind }],
            }, 4, false);

        Assert.False(PlatformWorldCapabilities.From(Contract(), 4, false).SynchronousExports);
        Assert.True(With(CanonicalAbiFunctionKind.Function).SynchronousExports);
        Assert.True(With(CanonicalAbiFunctionKind.ExportedResourceDestructor).SynchronousExports);
        Assert.False(With(CanonicalAbiFunctionKind.ExportedResourceRep).SynchronousExports);
    }

    private static PlatformWorldCallRewriter Rewriter(
        MethodInstanceModel? target, bool eventLoop) => new(
        new FixedMethodResolver(target),
        new Symbols(),
        PlatformWorldCapabilities.Of(eventLoop, eventLoop, eventLoop));

    private static CilMethodBody Body(CilOperation callOperation) => new(
        Caller,
        1,
        [],
        [
            new(0, 1, callOperation, new CilOperand.None()),
            new(1, 2, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(3)),
            new(2, 3, CilOperation.Return, new CilOperand.None()),
            new(3, 4, CilOperation.Return, new CilOperand.None()),
        ]);

    private static MethodInstanceModel Switch(string name = "ImportsEventLoop")
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4);
        var definition = new MethodDefinitionModel(
            Key(0x06000002),
            PlatformWorldType,
            name,
            IsStatic: true,
            signature,
            0);
        return new(
            definition,
            CliTypeIdentity.Named(Assembly, "System.Runtime.InteropServices", "PlatformWorld", isValueType: false),
            [],
            signature);
    }

    private static ComponentBoundaryContract Contract(params CanonicalAbiFunction[] imports) =>
        new("netwasm:platform@1.0.0", "platform", [.. imports], []);

    private static CanonicalAbiFunction Import(
        string function,
        string interfaceName = "netwasm:runtime/reactor-host@1.0.0") =>
        new(interfaceName, function, Key(0x06000010), [], null);

    private static EntityKey Key(int token) => new(Assembly, token);

    private sealed class FixedMethodResolver(MethodInstanceModel? method) : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => method;
    }

    private sealed class Symbols : ISymbolFormatter
    {
        public string Format(EntityKey key) => key == PlatformWorldType
            ? "System.Runtime.InteropServices.PlatformWorld"
            : key == NetWasmHostType
                ? "System.Runtime.InteropServices.NetWasmHost"
                : key == OtherType
                    ? "Fixtures.Other"
                    : "Fixtures.Caller";

        public string Format(MethodDefinitionModel method) =>
            $"{Format(method.DeclaringType)}::{method.Name}";
    }
}
