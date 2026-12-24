// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncGuardBuilderTests
{
    private readonly FakeRuntimeAsyncMembers _members = new();
    private readonly FakeContextRestores _restores = new();
    private readonly Guards _guards = new();

    private RuntimeAsyncGuardBuilder Builder() => new(() => _members, _guards, _restores);

    [Theory]
    [InlineData("plain", true, false)]
    [InlineData("state machine", false, false)]
    [InlineData("iterator", true, true)]
    [InlineData("iterator disposal", true, true)]
    public void GuardsTheActivationAsItsKindAsks(string kind, bool passesThrough, bool isIterator)
    {
        var lowered = With(Method("Run", Task()), definition => kind switch
        {
            "state machine" => definition with { StateMachineMoveNext = Key(0x06000009) },
            "iterator" => definition with { AsyncIteratorMoveNext = Key(0x06000009) },
            "iterator disposal" => definition with { AsyncIteratorDisposeOf = Key(0x06000009) },
            _ => definition,
        });
        var method = Lowered() with { Method = Method("Activation", Task()), Lowered = lowered };
        var locals = Locals();
        var exits = new RuntimeAsyncExits();

        var guard = Builder().Build(method, locals, exits, neverSuspends: false);

        Assert.Same(_guards.Result, guard);
        Assert.Same(method.Method, _guards.Activation);
        var request = _guards.Request!;
        Assert.Same(lowered, request.Lowered);
        Assert.Same(method.Method, request.Activation);
        Assert.Same(locals.Mode, request.Mode);
        Assert.Same(locals.Direct, request.Direct);
        Assert.Equal(passesThrough, request.PassesThrough);
        Assert.Equal(isIterator, request.IsIterator);
        Assert.Same(locals.ContextsChanged, request.ContextsChanged);
        Assert.Same(exits.TryStart, request.TryStart);
        Assert.Equal(_members.Exception.Key, request.ExceptionType);
        Assert.Equal(CliTypeIdentity.FromDefinition(_members.Exception), request.ExceptionTypeIdentity);
        var handled = request.Catch;
        Assert.Same(exits.Handler, handled.Handler);
        Assert.Same(exits.HandlerEnd, handled.HandlerEnd);
        Assert.Same(locals.Exception, handled.Exception);
        Assert.Same(locals.Mode, handled.Mode);
        Assert.Equal(["Nop"], Text(handled.Restore));
        Assert.Equal(["RestoreContexts"], _restores.Helpers);
        Assert.Null(handled.Direct);
        Assert.Same(exits.Suspension, handled.ResumedExit);
        Assert.Equal("Faulted", handled.Faulted.Definition.Name);
        Assert.Same(locals.Faulted, handled.FaultedTask);
        Assert.Same(exits.Fault, handled.FaultExit);
    }

    [Fact]
    public void GivesTheCatchOfABodyThatNeverSuspendsNoResumedExit()
    {
        Builder().Build(Lowered(), Locals(), new RuntimeAsyncExits(), neverSuspends: true);

        Assert.Null(_guards.Request!.Catch.ResumedExit);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncGuardBuilder(null!, _guards, _restores));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncGuardBuilder(() => _members, null!, _restores));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncGuardBuilder(() => _members, _guards, null!));
    }

    private sealed class Guards : IRuntimeAsyncActivationGuardSelector, IRuntimeAsyncActivationGuard
    {
        public RuntimeAsyncGuard Result { get; } = new([], [], [], null, false);

        public MethodInstanceModel? Activation { get; private set; }

        public RuntimeAsyncGuardRequest? Request { get; private set; }

        public IRuntimeAsyncActivationGuard Select(MethodInstanceModel activation)
        {
            Activation = activation;
            return this;
        }

        public RuntimeAsyncGuard Guard(RuntimeAsyncGuardRequest request)
        {
            Request = request;
            return Result;
        }
    }
}
