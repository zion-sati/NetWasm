// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncFrameSlotBuilderTests
{
    private readonly Frames _frames = new();

    // Suspensions share slots by type; the frame has the most of each type that any keeps.
    [Fact]
    public void GivesEachSuspensionSlotsOfItsValuesTypes()
    {
        var pointer = CliTypeIdentity.UnmanagedPointer(Integer);
        var modified = CliTypeIdentity.Modified(Reference, Class("IsVolatile"), isRequired: true);
        ImmutableArray<RuntimeAsyncSite> sites =
        [
            Site(1, 0) with { Saved = Saved(Integer, Reference) },
            Site(2, 1) with { Saved = Saved(Integer, Integer, pointer, modified) },
        ];

        var slots = new RuntimeAsyncFrameSlotBuilder(() => _frames).Build(sites, [Integer], Task());

        var native = CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt);
        Assert.Equal([Integer, Reference, Integer, native], _frames.Slots);
        Assert.Equal([Integer], _frames.Parameters);
        Assert.Equal(Task(), _frames.Returned);
        Assert.Equal([[0, 1], [0, 2, 3, 1]], slots.Sites.Select(site => site.ToArray()));
        Assert.Equal(Class("Frame"), slots.Type);
        Assert.Equal(_frames.Paths, slots.Paths);
    }

    [Fact]
    public void GivesAFunctionPointerANativeIntegerSlot()
    {
        var function = CliTypeIdentity.FunctionPointer(
            new CliFunctionPointerSignature(0, 0, 0, new MethodSignatureModel(Nothing, [])));

        new RuntimeAsyncFrameSlotBuilder(() => _frames)
            .Build([Site(1, 0) with { Saved = Saved(function) }], [], Task());

        Assert.Equal(CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt), Assert.Single(_frames.Slots));
    }

    [Fact]
    public void RequiresItsCollaborators() => Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncFrameSlotBuilder(null!));

    private static ImmutableArray<RuntimeAsyncSavedValue> Saved(params CliTypeIdentity[] types) =>
        [.. types.Select(type => new RuntimeAsyncSavedValue(type, null, new CilBodyLocal(type)))];

    private sealed class Frames : IRuntimeAsyncFrameLayoutResolver
    {
        public ImmutableArray<CliTypeIdentity> Slots { get; private set; }

        public ImmutableArray<CliTypeIdentity> Parameters { get; private set; }

        public CliTypeIdentity? Returned { get; private set; }

        public ImmutableArray<ImmutableArray<FieldInstanceModel>> Paths { get; } = [[Field("Slot0", Integer)]];

        public RuntimeAsyncFrameLayout Resolve(ImmutableArray<CliTypeIdentity> slots,
            ImmutableArray<CliTypeIdentity> parameters, CliTypeIdentity returnType)
        {
            (Slots, Parameters, Returned) = (slots, parameters, returnType);
            return new(Class("Frame"), Paths);
        }
    }
}
