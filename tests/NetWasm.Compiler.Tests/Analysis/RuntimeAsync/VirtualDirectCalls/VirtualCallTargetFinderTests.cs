// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.RuntimeAsync.VirtualDirectCalls.VirtualDirectFixtures;

namespace NetWasm.Compiler.Tests.Analysis.RuntimeAsync.VirtualDirectCalls;

// The methods the call after a request may reach: its dispatch site's targets, or the method it binds, when emission calls
// that method's own body.
public sealed class VirtualCallTargetFinderTests
{
    private readonly Declinable _declinable = new();

    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual)]
    public void ACallBindingNoSiteReachesTheMethodItBinds(CilOperation operation)
    {
        var target = Method(10, "Target");
        var caller = Managed(Method(20, "Caller"), Nop(), Call(target, operation), Return());

        var found = Finder().Find(Program([caller]), caller, caller.Body.Instructions[1]);

        Assert.Equal([target], found);
    }

    [Fact]
    public void ACallWithADispatchSiteReachesItsTargets()
    {
        var declaration = Method(10, "Declared");
        var first = Method(11, "First");
        var second = Method(12, "Second");
        var caller = Managed(Method(20, "Caller"), Nop(), Call(declaration, CilOperation.CallVirtual), Return());

        var found = Finder().Find(Program([caller], Site(caller, declaration, first, second)), caller, caller.Body.Instructions[1]);

        Assert.Equal([first, second], found);
    }

    [Theory]
    [InlineData("not a call")]
    [InlineData("a call without a method")]
    [InlineData("a delegate's Invoke")]
    [InlineData("a method that cannot decline")]
    public void ACallItCannotReadReachesNothing(string kind)
    {
        var target = Method(10, "Target");
        var call = kind switch
        {
            "not a call" => new CilInstruction(1, 2, CilOperation.LoadNull, new CilOperand.None()),
            "a call without a method" => new CilInstruction(1, 2, CilOperation.CallVirtual, new CilOperand.Index(0)),
            _ => Call(target, CilOperation.CallVirtual),
        };
        var caller = Managed(Method(20, "Caller"), Nop(), call, Return());
        if (kind == "a method that cannot decline") _declinable.Blocked.Add(target.Definition.Key);
        var delegates = kind == "a delegate's Invoke" ? new FixtureDelegates(OwnerType) : new FixtureDelegates();

        Assert.Null(new VirtualCallTargetFinder(delegates, _declinable).Find(Program([caller]), caller, caller.Body.Instructions[1]));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var finder = Finder();
        var caller = Managed(Method(20, "Caller"), Nop(), Return());

        Assert.Throws<ArgumentNullException>(() => new VirtualCallTargetFinder(null!, _declinable));
        Assert.Throws<ArgumentNullException>(() => new VirtualCallTargetFinder(new FixtureDelegates(), null!));
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, caller, caller.Body.Instructions[0]));
        Assert.Throws<ArgumentNullException>(() => finder.Find(Program([caller]), null!, caller.Body.Instructions[0]));
        Assert.Throws<ArgumentNullException>(() => finder.Find(Program([caller]), caller, null!));
    }

    private VirtualCallTargetFinder Finder() => new(new FixtureDelegates(), _declinable);

    private sealed class Declinable : IDeclinableMethodProver
    {
        public HashSet<EntityKey> Blocked { get; } = [];

        public bool Prove(MethodInstanceModel method) => !Blocked.Contains(method.Definition.Key);
    }
}
