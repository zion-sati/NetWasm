// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncBodyBuilderTests
{
    private readonly Parts _parts = new();

    private RuntimeAsyncBodyBuilder Builder() =>
        new(_parts, _parts, _parts, _parts, _parts, _parts, _parts, _parts, _parts, _parts);

    // One frame is typed for every suspension, and keeps the parameters only where the method resumes as itself.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void LaysOutTheBodyItsStepsCompose(bool suspends, bool resumesThroughAStub)
    {
        var lowered = Lowered() with { Parameters = [Integer] };
        if (resumesThroughAStub) lowered = lowered with { Resumes = Method("Stub") };
        _parts.Method = lowered;
        if (suspends) _parts.Sites = [Site(1, 0)];
        var method = Method("Run");
        var body = Body((CilOperation.Nop, null), (CilOperation.Return, null));

        var laid = Builder().Build(method, body);

        Assert.Equal(suspends ? [_parts.Point] : [], laid.SuspensionPoints);
        Assert.Same(suspends ? body : null, _parts.Described);
        if (!suspends) Assert.Same(_parts.Laid, laid);
        Assert.Same(method, _parts.ReadMethod);
        Assert.Equal(suspends ? 1 : 0, _parts.Framed);
        if (suspends) Assert.Equal(resumesThroughAStub ? [] : [Integer], _parts.Parameters);
        var request = _parts.Request!;
        Assert.Same(body, request.Body);
        Assert.Same(lowered, request.Method);
        Assert.Equal(suspends ? [0] : [], request.SiteAt.Keys);
        Assert.Equal(suspends, request.Frames is not null);
        Assert.Equal(suspends ? _parts.Slots.Type : null, request.Frame?.Type);
        Assert.Same(_parts.Composed, _parts.Assembled);
        Assert.Same(_parts.Draft, _parts.LaidDraft);
        Assert.Equal(body.MaxStack + 6, _parts.MaxStack);
    }

    [Fact]
    public void RequiresItsArgumentsAndCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => Builder().Build(null!, Body()));
        Assert.Throws<ArgumentNullException>(() => Builder().Build(Method("Run"), null!));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncBodyBuilder(null!, _parts, _parts, _parts, _parts, _parts, _parts, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncBodyBuilder(_parts, null!, _parts, _parts, _parts, _parts, _parts, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncBodyBuilder(_parts, _parts, null!, _parts, _parts, _parts, _parts, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncBodyBuilder(_parts, _parts, _parts, null!, _parts, _parts, _parts, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncBodyBuilder(_parts, _parts, _parts, _parts, null!, _parts, _parts, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncBodyBuilder(_parts, _parts, _parts, _parts, _parts, null!, _parts, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncBodyBuilder(_parts, _parts, _parts, _parts, _parts, _parts, null!, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncBodyBuilder(_parts, _parts, _parts, _parts, _parts, _parts, _parts, null!, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncBodyBuilder(_parts, _parts, _parts, _parts, _parts, _parts, _parts, _parts, null!, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncBodyBuilder(_parts, _parts, _parts, _parts, _parts, _parts, _parts, _parts, _parts, null!));
    }

    private sealed class Parts : IRuntimeAsyncMethodReader, IRuntimeAsyncSitePlanner, IRuntimeAsyncLocalBuilder,
        IRuntimeAsyncFrameSlotBuilder, IRuntimeAsyncDispatchPlanner, IRuntimeAsyncCallOffsetFinder,
        IRuntimeAsyncBodyComposer, IRuntimeAsyncDraftAssembler, ICilBodyLayout, IRuntimeAsyncSuspensionDescriber
    {
        public RuntimeAsyncMethod Method { get; set; } = null!;

        public ImmutableArray<RuntimeAsyncSite> Sites { get; set; } = [];

        public CilMethodBody Laid { get; } = Body();

        public RuntimeAsyncFrameSlots Slots { get; } = new(Class("Frame"), [], []);

        public CilBodyDraft Draft { get; } = new([], [], []);

        public RuntimeAsyncComposedBody? Composed { get; private set; }

        public RuntimeAsyncComposedBody? Assembled { get; private set; }

        public RuntimeAsyncRewriteRequest? Request { get; private set; }

        public MethodInstanceModel? ReadMethod { get; private set; }

        public int Framed { get; private set; }

        public ImmutableArray<CliTypeIdentity> Parameters { get; private set; }

        public CilBodyDraft? LaidDraft { get; private set; }

        public int MaxStack { get; private set; }

        public SuspensionPoint Point { get; } = new(1, "place", "kept");

        public CilMethodBody? Described { get; private set; }

        public ImmutableArray<SuspensionPoint> Describe(CilMethodBody body, RuntimeAsyncSitePlan plan, RuntimeAsyncFrameSlots frames)
        {
            Assert.Same(Slots, frames);
            Described = body;
            return [Point];
        }

        RuntimeAsyncMethod IRuntimeAsyncMethodReader.Read(MethodInstanceModel method)
        {
            ReadMethod = method;
            return Method;
        }

        public RuntimeAsyncSitePlan Plan(RuntimeAsyncMethod method, CilMethodBody body) =>
            new(new(new([], [], []), ImmutableDictionary<int, CilBodyLabel>.Empty),
                new(Sites, new Dictionary<int, RuntimeAsyncSite>()), []);

        public RuntimeAsyncLocals Build(RuntimeAsyncMethod method) => Locals();

        public RuntimeAsyncFrameSlots Build(ImmutableArray<RuntimeAsyncSite> sites,
            ImmutableArray<CliTypeIdentity> parameters, CliTypeIdentity returnType)
        {
            Framed++;
            Parameters = parameters;
            return Slots;
        }

        public RuntimeAsyncDispatchPlan Plan(CilMethodBody body, ImmutableArray<RuntimeAsyncSite> sites,
            IReadOnlyDictionary<int, CilBodyLabel> labels) => Dispatch();

        public RuntimeAsyncCallOffsets Find(CilMethodBody body, RuntimeAsyncSiteSplit split) => Calls();

        public RuntimeAsyncComposedBody Compose(RuntimeAsyncRewriteRequest request)
        {
            Request = request;
            return Composed = new([], new([], [], [], null, false), request.Frame);
        }

        public CilBodyDraft Assemble(CilBodyDraft source, RuntimeAsyncLocals locals, IReadOnlyList<CilBodyLocal> siteLocals,
            RuntimeAsyncComposedBody body, IReadOnlyDictionary<int, CilBodyLabel> runStarts)
        {
            Assembled = body;
            return Draft;
        }

        public CilMethodBody Lay(CilBodyDraft draft, MethodInstanceModel method, int maxStack)
        {
            (LaidDraft, MaxStack) = (draft, maxStack);
            return Laid;
        }
    }
}
