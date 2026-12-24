// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class BarebonesSiteFinderTests
{
    private static readonly BarebonesConstruct Throw = new(4, "throw");
    private static readonly BarebonesConstruct Array = new(4, "array");
    private static readonly BarebonesConstruct Later = new(9, "throw");

    // Two instances of one generic method read the same IL: each of its constructs is one site.
    [Fact]
    public void EveryReadersConstructOfEveryMethodIsFoundOnce()
    {
        var first = ValidationTestData.Method() with { Key = new(EmissionFixtures.App, 0x06000011), Name = "First" };
        var generic = ValidationTestData.Method() with { Key = new(EmissionFixtures.App, 0x06000012), Name = "Generic" };
        var program = ValidationTestData.Program() with
        {
            Methods = new[] { Body(first) }.ToDictionary(body => body.Method.Definition.Key).ToProgramDictionary(),
            ConstructedMethods = new Dictionary<string, ManagedMethodBody> { ["a"] = Body(generic), ["b"] = Body(generic) }.ToProgramDictionary(),
        };
        var reachability = BarebonesFixtures.Program(program);
        var library = new RecordingAttributor();
        var finder = new BarebonesSiteFinder([
            Reader(body => body.Method.Name == "First" ? [Throw, Later] : [Throw]), Reader(_ => [Array])], library);

        var sites = finder.Find(reachability, EmissionFixtures.Options);

        Assert.Equal(7, library.Sites.Length);
        Assert.Same(reachability, library.Program);

        Assert.Equal(
            [("First", Throw), ("First", Later), ("First", Array), ("Generic", Throw), ("Generic", Array)],
            sites.Select(static site => (site.Method.Definition.Name, site.Construct)));
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => new BarebonesSiteFinder(null!, new RecordingAttributor()));
        Assert.Throws<ArgumentNullException>(() => new BarebonesSiteFinder([], null!));
        Assert.Throws<ArgumentNullException>(() => new BarebonesSiteFinder([], new RecordingAttributor()).Find(null!, EmissionFixtures.Options));
        Assert.Throws<ArgumentNullException>("options",
            () => new BarebonesSiteFinder([], new RecordingAttributor()).Find(BarebonesFixtures.Program(), null!));
    }

    private static ManagedMethodBody Body(MethodDefinitionModel method) => ValidationTestData.ManagedMethodBody(
        [new(0, 1, CilOperation.Return, new CilOperand.None())], method,
        ValidationTestData.Instance() with { Definition = method });

    private static IBarebonesConstructReader Reader(Func<CilMethodBody, IEnumerable<BarebonesConstruct>> read) =>
        EmissionFixtures.Fake<IBarebonesConstructReader>((_, arguments) => read((CilMethodBody)arguments[0]!));

    private sealed class RecordingAttributor : ILibrarySiteAttributor
    {
        public ImmutableArray<BarebonesSite> Sites { get; private set; } = [];
        public ProgramReachability? Program { get; private set; }

        public ImmutableArray<BarebonesSite> Attribute(ImmutableArray<BarebonesSite> sites, ProgramReachability program)
        {
            (Sites, Program) = (sites, program);
            return sites;
        }
    }
}
