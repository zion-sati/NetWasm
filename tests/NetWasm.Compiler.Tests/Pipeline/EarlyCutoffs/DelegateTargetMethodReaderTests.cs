// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class DelegateTargetMethodReaderTests
{
    private static readonly MethodInstanceModel Caller = Method(0x06000001);
    private static readonly MethodInstanceModel Lambda = OfAnObject(Method(0x06000002)), Constructed = OfAnObject(Instantiation(0x06000003));
    private static readonly MethodInstanceModel Static = Lambda with { Definition = Lambda.Definition with { IsStatic = true } };
    private static readonly MethodInstanceModel Starting = Static with { Definition = Static.Definition with { Key = new(App, 0x06000004) } };
    private static readonly MethodInstanceModel OfAStruct = Lambda with { DeclaringType = CliTypeIdentity.Named(App, "", "Value", true) };

    private static readonly MethodInstanceModel Making = Method(0x06000005) with { Definition = Method(0x06000005).Definition with { DeclaringType = new(App, 0x02000030) } };

    [Fact]
    public void AMethodOfAnObjectADelegateIsMadeOfIsCalled() =>
        Assert.Equal([new(Item(Lambda), Lambda.Definition), new(Item(Constructed), Constructed.Definition, Constructed)], Read([Lambda, Constructed]));

    // The analysis has the place where the code loads its address for the delegate too, but no other call.
    [Fact]
    public void SoIsOneWhoseAddressIsLoaded()
    {
        var (loaded, constructed) = (Site(ManagedCallOperation.LoadFunction, Lambda), Site(ManagedCallOperation.LoadFunction, Constructed));

        Assert.Equal([new(Item(loaded), Lambda.Definition), new(Item(constructed), Constructed.Definition, Constructed)], Read([], loaded, constructed,
            Site(ManagedCallOperation.LoadVirtualFunction, Lambda), Site(ManagedCallOperation.Direct, Lambda),
            loaded with { ConstrainedType = Lambda.DeclaringType }, Site(ManagedCallOperation.LoadFunction, Starting), Site(ManagedCallOperation.LoadFunction, OfAStruct)));
    }

    // Such a pointer is called as it is, or given to an object that keeps it.
    [Fact]
    public void OneWhoseAddressIsLoadedForAnythingElseIsNot()
    {
        var loaded = Site(ManagedCallOperation.LoadFunction, Static);

        Assert.Empty(ReadBefore(Lambda, [], loaded));
        Assert.Empty(ReadBefore(null, [], loaded));
        // A delegate that takes a pointer is called with it.
        Assert.Empty(ReadBefore(null, [], loaded, new(new(new(Caller.CanonicalName), 9), ManagedCallOperation.Virtual, new(Making.CanonicalName), Making, null)));
        Assert.Empty(ReadBefore(Making, [], loaded with { Key = new(new(Caller.CanonicalName), 1) }));
    }

    // It is called without an object, be its type a struct or not.
    [Fact]
    public void AndAStaticMethod()
    {
        var ofAStruct = Static with { DeclaringType = OfAStruct.DeclaringType };

        Assert.Equal([new(Item(Static), Static.Definition), new(Item(ofAStruct), ofAStruct.Definition)], Read([Static, ofAStruct]));
    }

    // The one needs its type's static constructor first, and the other its object unboxed.
    [Fact]
    public void AMethodThatStartsItsTypeAndOneOfAStructAreNot() => Assert.Empty(Read([Starting, OfAStruct]));

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new DelegateTargetMethodReader(new ProgramItemHasher(), new Triggers(null));

        Assert.Throws<ArgumentNullException>("hasher", () => new DelegateTargetMethodReader(null!, new Triggers(null)));
        Assert.Throws<ArgumentNullException>("triggers", () => new DelegateTargetMethodReader(new ProgramItemHasher(), null!));
        Assert.Throws<ArgumentNullException>("analysis", () => reader.Read(null!, NoSites, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("sites", () => reader.Read(EditedMethodFixtures.Analysis(Caller), null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(EditedMethodFixtures.Analysis(Caller), NoSites, null!));
    }

    private static InputFingerprint Item(MethodInstanceModel method) => new ProgramItemHasher().Hash(ProgramItemKinds.CallableMethods, method.CanonicalName);

    private static InputFingerprint Item(ManagedCallSite site) => new ProgramItemHasher().Hash(ProgramItemKinds.CallSites, ProgramItemNames.Of(site));

    private static ManagedCallSite Site(ManagedCallOperation operation, MethodInstanceModel target) =>
        new(new(new(Caller.CanonicalName), 3), operation, new(target.CanonicalName), target, null);

    private static MethodInstanceModel OfAnObject(MethodInstanceModel method) => method with
    {
        Definition = method.Definition with { IsStatic = false },
        DeclaringType = CliTypeIdentity.Named(App, "", "Unit", false),
    };

    private static CalledMethod[] Read(MethodInstanceModel[] callable, params ManagedCallSite[] sites) => ReadBefore(Making, callable, sites);

    // The addresses are loaded at 3, and an object is made after that.
    private static CalledMethod[] ReadBefore(MethodInstanceModel? made, MethodInstanceModel[] callable, params ManagedCallSite[] sites)
    {
        var none = new CilOperand.None();
        var analysis = EditedMethodFixtures.Analysis(Caller, new(1, 3, CilOperation.LoadNull, none), new(3, 9, CilOperation.LoadFunction, none), new(9, 14, CilOperation.NewObject, none),
            new(14, 15, CilOperation.Return, none));
        if (made is not null) sites = [.. sites, new(new(new(Caller.CanonicalName), 9), ManagedCallOperation.Construct, new(made.CanonicalName), made, null)];
        return [.. new DelegateTargetMethodReader(new ProgramItemHasher(), new Triggers(Starting.Definition.Key)).Read(
            analysis with { Instructions = analysis.Instructions with { CallableMethods = [.. callable], CallSites = [.. sites] } }, NoSites, Metadata())];
    }

    // Type 0x02000030 is a delegate.
    private static ProgramMetadataServices Metadata() => new(ValidationTestData.Types(), ValidationTestData.Fields(), ValidationTestData.Methods(), ValidationTestData.Symbols(), new Delegates(), null!, new(() => null!))
    { RemainingTypes = new HashSet<EntityKey>() };

    private sealed class Delegates : ITypeClassifier
    {
        public bool IsDelegateType(EntityKey type) => type.MetadataToken == 0x02000030;
    }

    private sealed class Triggers(EntityKey? starting) : IMethodInitializationTriggerClassifierFactory, IMethodInitializationTriggerClassifier
    {
        public IMethodInitializationTriggerClassifier Create(ITypeRepository types, IMethodRepository methods) => this;

        public bool Classify(MethodDefinitionModel method) => method.Key == starting;
    }
}
