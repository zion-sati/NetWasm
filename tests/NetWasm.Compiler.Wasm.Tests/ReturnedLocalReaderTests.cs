// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// The local a returning block returns: `ldloc V`, or the view `ldloca V; call Unsafe.As<A, B>; ldobj B` of V's bytes as
// the return type, where A is V's type and B the return type, of one size, neither holding a reference, with any nops
// after it. A generic method's instance closes the types its body names; a local whose type stays open is not read.
public sealed class ReturnedLocalReaderTests
{
    private static readonly AssemblyIdentity Program = new("Program");
    private static readonly CliTypeIdentity Impl = Value("Impl");
    private static readonly CliTypeIdentity Pub = Value("Pub");
    private static readonly CliTypeIdentity Big = Value("Big");
    private static readonly CliTypeIdentity Held = Value("Held");
    private static readonly CliTypeIdentity Spanned = Value("Spanned");
    private static readonly CliTypeIdentity Box = CliTypeIdentity.Named(Program, "", "Box", isValueType: false);
    private static readonly CliTypeIdentity Open = CliTypeIdentity.GenericParameter(method: true, 0);
    private static readonly EntityKey AsKey = Key(0x06000010);
    private static readonly EntityKey AsRefKey = Key(0x06000011);
    private static readonly EntityKey Plain = Key(0x06000012);

    [Fact]
    public void RejectsAMissingMethod() =>
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!, Whole(), Pub));

    [Fact]
    public void RejectsAMissingReturnType() =>
        Assert.Throws<ArgumentNullException>(() => Reader().Read(Method(Impl), Whole(), null!));

    // The return begins at the ldloc, which leaves the value.
    [Fact]
    public void ALocalReturnedWholeIsRead() =>
        Assert.Equal(new ReturnedLocal(0, 1, 1, Impl), Reader().Read(Method(Impl), Whole(), Impl));

    [Fact]
    public void AGenericMethodsInstanceClosesTheLocalsType() =>
        Assert.Equal(new ReturnedLocal(0, 1, 1, Impl), Reader().Read(Method(Open, Closing()), Whole(), Impl));

    // A pass that removes the store and load of a temporary between the ldloc and the ret leaves two nops.
    [Fact]
    public void NopsAfterALocalReturnedWholeAreSkipped() =>
        Assert.Equal(new ReturnedLocal(0, 1, 1, Impl), Reader().Read(Method(Impl), [.. Whole(), .. Nops(2, 2)], Impl));

    [Fact]
    public void NopsAloneReturnNoLocal() => Assert.Null(Reader().Read(Method(Impl), Nops(0, 2), Impl));

    [Fact]
    public void ALocalOfAnOpenTypeIsNotRead()
    {
        Assert.Null(Reader().Read(Method(Open), Whole(), Impl));
        Assert.Null(Reader().Read(Method(Open), View(), Pub));
    }

    // The return begins at the ldloca; the ldobj leaves the value.
    [Fact]
    public void AViewOfTheLocalsBytesIsRead() =>
        Assert.Equal(new ReturnedLocal(0, 1, 3, Impl), Reader().Read(Method(Impl), View(), Pub));

    [Fact]
    public void NopsAfterAViewAreSkipped() =>
        Assert.Equal(new ReturnedLocal(0, 1, 3, Impl), Reader().Read(Method(Impl), [.. View(), .. Nops(4, 2)], Pub));

    // A generic method's view names A open; its instance closes it.
    [Fact]
    public void AGenericMethodsInstanceClosesTheViewsTypes() =>
        Assert.Equal(new ReturnedLocal(0, 1, 3, Impl), Reader().Read(Method(Open, Closing()), View(from: Open), Pub));

    // ldarg; ldobj: no local.
    [Fact]
    public void ALoadThroughAnotherAddressIsNotRead() =>
        Assert.Null(Reader().Read(Method(Impl),
            [I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), I(1, CilOperation.LoadObject)], Pub));

    [Fact]
    public void ACallOtherThanUnsafeAsIsNotAView()
    {
        Assert.Null(Reader().Read(Method(Impl), View(call: Plain), Pub));
        Assert.Null(Reader().Read(Method(Impl), View(call: AsRefKey), Pub));
    }

    [Fact]
    public void AViewOfOneTypeArgumentIsNotRead() =>
        Assert.Null(Reader().Read(Method(Impl), View(arguments: [Impl]), Pub));

    [Fact]
    public void AViewOfAReferenceTypedLocalIsNotRead() =>
        Assert.Null(Reader().Read(Method(Box), View(from: Box), Pub));

    // Unsafe.As<A, B> with A or B left open by a method of no instance.
    [Fact]
    public void AViewOfAnOpenTypeIsNotRead()
    {
        Assert.Null(Reader().Read(Method(Impl), View(from: Open), Pub));
        Assert.Null(Reader().Read(Method(Impl), View(to: Open), Pub));
    }

    // A must be V's type, B and the ldobj's type the return type.
    [Fact]
    public void AViewOfOtherTypesIsNotRead()
    {
        Assert.Null(Reader().Read(Method(Impl), View(from: Pub), Pub));
        Assert.Null(Reader().Read(Method(Impl), View(to: Impl), Pub));
        Assert.Null(Reader(read: Impl).Read(Method(Impl), View(), Pub));
    }

    [Fact]
    public void AViewOfAnotherSizeIsNotRead() =>
        Assert.Null(Reader().Read(Method(Big), View(from: Big), Pub));

    // A reference, or a by-reference, in either type.
    [Fact]
    public void AViewOfATypeHoldingAReferenceIsNotRead()
    {
        Assert.Null(Reader().Read(Method(Held), View(from: Held), Pub));
        Assert.Null(Reader(read: Spanned).Read(Method(Impl), View(to: Spanned), Spanned));
    }

    // The given number of nops, from the given offset.
    private static ImmutableArray<CilInstruction> Nops(int at, int count) =>
        [.. Enumerable.Range(at, count).Select(offset => I(offset, CilOperation.Nop))];

    // nop; ldloc 0.
    private static ImmutableArray<CilInstruction> Whole() =>
        [I(0, CilOperation.Nop), I(1, CilOperation.LoadLocal, new CilOperand.Index(0))];

    // nop; ldloca 0; call <call><from, to>; ldobj.
    private static ImmutableArray<CilInstruction> View(CliTypeIdentity? from = null, CliTypeIdentity? to = null, EntityKey? call = null,
        ImmutableArray<CliTypeIdentity>? arguments = null)
    {
        var definition = new MethodDefinitionModel(call ?? AsKey, TypeKey, "As", true, new MethodSignatureModel(Pub, []), 1);
        var view = new MethodInstanceModel(definition, Value("Unsafe"), arguments ?? [from ?? Impl, to ?? Pub], definition.Signature);
        return
        [
            I(0, CilOperation.Nop), I(1, CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
            I(2, CilOperation.Call, new CilOperand.MethodInstance(view)), I(3, CilOperation.LoadObject),
        ];
    }

    // An instance of the method that closes its type parameter as Impl.
    private static MethodInstanceModel Closing()
    {
        var definition = new MethodDefinitionModel(EntryKey, TypeKey, "Make", true, new MethodSignatureModel(Pub, []), 1);
        return new MethodInstanceModel(definition, Value("Maker"), [Impl], definition.Signature);
    }

    // A method whose one local is of the given type.
    private static StructuredMethod Method(CliTypeIdentity local, MethodInstanceModel? instance = null)
    {
        var definition = new MethodDefinitionModel(EntryKey, TypeKey, "Make", true, new MethodSignatureModel(Pub, []), 1);
        return new StructuredMethod(new(definition, instance, 2, [CliValueKind.ValueType], [local], []), new(0),
            ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty, StructuredSequence.Empty, [], [], []);
    }

    private static ReturnedLocalReader Reader(CliTypeIdentity? read = null)
    {
        var fixture = new Fixture(read ?? Pub);
        return new ReturnedLocalReader(fixture, fixture, fixture);
    }

    private static CliTypeIdentity Value(string name) => CliTypeIdentity.Named(Program, "", name, isValueType: true);

    // Unsafe.As is AsKey, Unsafe.AsRef AsRefKey. Impl, Pub, Held and Spanned are 16 bytes, Big 24; Held holds a reference
    // and Spanned a by-reference. An ldobj reads the given type.
    private sealed class Fixture(CliTypeIdentity read) : IRuntimeIntrinsicRegistry, IValueLayoutProvider, ICilTypeOperandResolver
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = method == AsKey ? RuntimeIntrinsic.UnsafeAs : RuntimeIntrinsic.UnsafeAsRef;
            return method == AsKey || method == AsRefKey;
        }

        public ValueLayout GetValueLayout(CliTypeIdentity type) =>
            new(type, type == Big ? 24 : 16, 8, type == Held ? [0] : []) { ByReferenceOffsets = type == Spanned ? [8] : [] };

        public CliTypeIdentity Resolve(CilInstruction instruction, MethodInstanceModel? methodInstance) => read;
    }
}
