// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncSiteFinderTests
{
    private readonly FakeRuntimeAsyncMembers _members = new();

    private RuntimeAsyncSiteFinder Finder() => new(() => _members, CilStackTypeResolverFactory.Create(new FakeFields()), new HandlerInstructionMarker(),
        new RuntimeAsyncRejectionBuilder(new FakeSymbols()), RuntimeAsyncAwaitClassifierFactory.Create());

    [Fact]
    public void NumbersTheAwaitsAndKeepsWhatIsUnderEachOnTheStack()
    {
        var body = Body((CilOperation.LoadInt32, new CilOperand.ConstantI4(5)), (CilOperation.LoadNull, null), Await(),
            (CilOperation.Pop, null), (CilOperation.LoadNull, null), Await(), (CilOperation.Return, null));

        var sites = Finder().Find(Lowered(), body);

        Assert.Equal([1, 2], sites.Select(site => site.Number));
        Assert.Equal([2, 5], sites.Select(site => site.Offset));
        Assert.Equal([Integer], sites[0].SpillTypes);
        Assert.Empty(sites[1].SpillTypes);
        Assert.Equal(Task(), sites[0].Awaited);
        Assert.False(sites[0].IsAwaiter);
        Assert.Null(sites[0].DirectCallOffset);
    }

    [Theory]
    [InlineData("unfollowed", "has an instruction the runtime async lowering does not follow")]
    [InlineData("unreachable", "has an await the runtime async lowering cannot reach")]
    [InlineData("untyped", "IL_0002, under the awaited value: a value of unknown type")]
    [InlineData("reference", "IL_0002, under the awaited value: ")]
    [InlineData("handler", "awaits inside an exception handler")]
    public void RejectsAnAwaitItCannotLower(string shape, string problem)
    {
        var body = shape switch
        {
            "unfollowed" => Body((CilOperation.CallVirtual, null), (CilOperation.Return, null)),
            "unreachable" => Body((CilOperation.Return, null), (CilOperation.LoadNull, null), Await(),
                (CilOperation.Return, null)),
            "untyped" => Body((CilOperation.LoadTypeToken, null), (CilOperation.LoadNull, null), Await(),
                (CilOperation.Pop, null), (CilOperation.Return, null)),
            "reference" => Body((CilOperation.LoadLocalAddress, new CilOperand.Index(0)), (CilOperation.LoadNull, null),
                Await(), (CilOperation.Pop, null), (CilOperation.Return, null)) with
            {
                Locals = [CliValueKind.I4],
                LocalSignatureTypes = [Integer],
            },
            _ => Body((CilOperation.LoadNull, null), Await(), (CilOperation.Return, null)) with
            {
                ExceptionRegions = [Region(CilExceptionRegionKind.Fault, 2, 1, 0, 2)],
            },
        };

        var exception = Assert.Throws<CompilerException>(() => Finder().Find(Lowered(), body));

        Assert.Contains(problem, exception.Diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        var stacks = CilStackTypeResolverFactory.Create(new FakeFields());
        var handlers = new HandlerInstructionMarker();
        var rejections = new RuntimeAsyncRejectionBuilder(new FakeSymbols());
        var awaits = RuntimeAsyncAwaitClassifierFactory.Create();

        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncSiteFinder(null!, stacks, handlers, rejections, awaits));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncSiteFinder(() => _members, null!, handlers, rejections, awaits));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncSiteFinder(() => _members, stacks, null!, rejections, awaits));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncSiteFinder(() => _members, stacks, handlers, null!, awaits));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncSiteFinder(() => _members, stacks, handlers, rejections, null!));
    }

    // A call of AsyncHelpers.Await(Task).
    private (CilOperation, CilOperand?) Await() => (CilOperation.Call, new CilOperand.MethodInstance(
        With(Method("Await", parameters: [Task()]), definition => definition with { DeclaringType = _members.AsyncHelpers })));

    private static RuntimeAsyncMethod Lowered()
    {
        var method = Method("Run", Task());
        return new(method, method, method, Task(), RuntimeAsyncAwaits.ResultShape.Task, null, []);
    }
}
