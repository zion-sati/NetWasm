// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class LibrarySiteAttributorTests
{
    private static readonly AssemblyIdentity Library = new("NetWasm.CoreLib");
    private static readonly BarebonesConstruct Array = new(7, "new char[]");

    private readonly Dictionary<string, MethodInstanceModel> _methods = [];
    private readonly Dictionary<string, string[]> _calls = [];

    // `a + b` calls Concat, whose own call allocates: the program's line is the one to change.
    [Fact]
    public void ALibrarySiteIsNamedAtTheProgramsCallThatReachesIt()
    {
        Program("Run", "Concat", "Length");
        CoreLib("Concat", "Copy", "Concat");
        CoreLib("Copy", "Allocate", "Concat");
        CoreLib("Allocate");
        CoreLib("Length");

        Assert.Equal(["Run@0: a call of Concat, which has new char[]"], Attribute(Site("Allocate"), Site("Copy")));
    }

    [Fact]
    public void AProgramsOwnSitesStayAndANewLibraryObjectIsOneSite()
    {
        Program("Run", "Constructor");
        CoreLib("Constructor");

        Assert.Equal(["Run@0: new List"], Attribute(new BarebonesSite(_methods["Run"], new(0, "new List")), Site("Constructor")));
    }

    // A call through a virtual slot resolves to the slot's declaration, not to the override it reaches.
    [Fact]
    public void ALibrarySiteThatNoCallOfTheProgramReachesStays()
    {
        Program("Run", "Length");
        CoreLib("Length");
        CoreLib("ToString");

        Assert.Equal(["ToString@7: new char[]"], Attribute(Site("ToString")));
    }

    [Fact]
    public void AProgramWithoutLibrarySitesIsNotSearched()
    {
        Program("Run");
        ImmutableArray<BarebonesSite> sites = [Site("Run")];

        Assert.Equal(sites, new LibrarySiteAttributor(EmissionFixtures.Fake<ICalledMethodResolverFactory>(
            (_, _) => throw new InvalidOperationException())).Attribute(sites, Reachability()));
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>("calledMethods", () => new LibrarySiteAttributor(null!));
        Assert.Throws<ArgumentNullException>("program", () => Attributor().Attribute([], null!));
    }

    private void Program(string name, params string[] calls) => Add(name, EmissionFixtures.App, calls);

    private void CoreLib(string name, params string[] calls) => Add(name, Library, calls);

    private void Add(string name, AssemblyIdentity assembly, string[] calls)
    {
        var token = _methods.Count + 1;
        _methods.Add(name, ValidationTestData.Instance() with
        {
            Definition = ValidationTestData.Method() with
            {
                Key = new(assembly, 0x06000000 + token),
                DeclaringType = new(assembly, 0x02000001),
                Name = name,
            },
            DeclaringType = CliTypeIdentity.Named(assembly, "", "Owner", false),
        });
        _calls.Add(name, calls);
    }

    private BarebonesSite Site(string method) => new(_methods[method], Array);

    private string[] Attribute(params BarebonesSite[] sites) =>
        [.. Attributor().Attribute([.. sites], Reachability())
            .Select(static site => $"{site.Method.Definition.Name}@{site.Construct.SourceOffset}: {site.Construct.Description}")];

    private static LibrarySiteAttributor Attributor() => new(EmissionFixtures.Fake<ICalledMethodResolverFactory>((_, _) =>
        EmissionFixtures.Fake<ICalledMethodResolver>((_, arguments) =>
            ((CilInstruction)arguments[0]!).Operand is CilOperand.MethodInstance called ? called.Value : null)));

    private ProgramReachability Reachability() => BarebonesFixtures.Program(ValidationTestData.Program() with
    {
        Methods = _methods.ToDictionary(static method => method.Value.Definition.Key, method => Body(method.Key, method.Value))
            .ToProgramDictionary(),
        ConstructedMethods = new Dictionary<string, ManagedMethodBody>().ToProgramDictionary(),
    });

    // Nops stand for the calls, so that the body needs no operands on its stack.
    private ManagedMethodBody Body(string name, MethodInstanceModel method) => ValidationTestData.ManagedMethodBody(
        [
            .. _calls[name].Select((called, index) =>
                new CilInstruction(index, index + 1, CilOperation.Nop, new CilOperand.MethodInstance(_methods[called]))),
            new(_calls[name].Length, _calls[name].Length + 1, CilOperation.Return, new CilOperand.None()),
        ], method.Definition, method);
}
