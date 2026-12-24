// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Analysis.Constants;

namespace NetWasm.Compiler.Tests.Units;

using static EarlyCutoffFixtures;

// A compile's inputs with what each analyzed method contributed to the program.
public sealed class MethodContributionAttacherTests
{
    private readonly MethodContributionAttacher _attacher = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => _attacher.Attach(null!, Program()));
        Assert.Throws<ArgumentNullException>(() => _attacher.Attach(Inputs(10), null!));
    }

    [Fact]
    public void AProgramThatAnalyzedNothingAddsNoContributions() =>
        Assert.Empty(_attacher.Attach(Inputs(10, contribution: 5), Program()).Contributions);

    [Fact]
    public void EachAnalyzedMethodBecomesARecordOfItsDefinitionAndFingerprint()
    {
        var program = Program() with
        {
            MethodContributions = new Dictionary<string, MethodContribution>
            {
                ["A"] = new(new EntityKey(new AssemblyIdentity("App"), 0x06000001), new(7, 8)),
                ["B"] = new(new EntityKey(new AssemblyIdentity("Lib"), 0x06000002), new(9, 10))
                {
                    FlowSites = [new(4, "Lib.Dispatched")],
                },
            },
        };

        var attached = _attacher.Attach(Inputs(10), program);

        Assert.Equal(2, attached.Contributions.Count);
        Assert.Equal(("App", 0x06000001, new InputFingerprint(7, 8)),
            (attached.Contributions["A"].Assembly, attached.Contributions["A"].Token, attached.Contributions["A"].Fingerprint));
        Assert.Equal(("Lib", 0x06000002, new InputFingerprint(9, 10)),
            (attached.Contributions["B"].Assembly, attached.Contributions["B"].Token, attached.Contributions["B"].Fingerprint));
        Assert.Equal([new FlowSiteRecord(4, "Lib.Dispatched")], attached.Contributions["B"].FlowSites.ToArray());
        Assert.Empty(attached.Contributions["A"].FlowSites);
    }

    [Fact]
    public void TheInputsKeepTheirAssembliesAndDropEarlierContributions()
    {
        var current = Inputs(10, contribution: 5);

        var attached = _attacher.Attach(current, Program());

        Assert.Equal(current.Assemblies.ToArray(), attached.Assemblies.ToArray());
        Assert.Empty(attached.Contributions);
    }

    private static ReachableProgram Program() => SoleAllocatedTypeFixtures.Program(SoleAllocatedTypeFixtures.Trivial());
}
