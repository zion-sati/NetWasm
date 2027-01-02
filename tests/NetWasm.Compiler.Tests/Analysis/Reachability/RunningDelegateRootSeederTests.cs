// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

namespace NetWasm.Compiler.Tests.Analysis.Reachability;

public sealed class RunningDelegateRootSeederTests
{
    private readonly ExpansionSession _closure = new();

    // As a program that makes a delegate of each: the method is reached and callable, and another delegate's Invoke is the runtime's.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMethodOfARunningDelegateIsCallable(bool invoke)
    {
        var (type, identity) = _closure.World.Define("Test.Program", 0, "Called");
        var method = _closure.World.GetMethod(_closure.World.GetTypeDefinition(type).Methods.Single());
        var instance = new MethodInstanceModel(method, identity, [], method.Signature);

        new RunningDelegateRootSeeder(new Inner(), new Kinds(invoke ? DelegateMethodKind.Invoke : DelegateMethodKind.None)).Seed(_closure.Session, null,
            ReachabilityRoots.Empty with { CallableMethods = [instance] }, []);

        Assert.Equal([instance.CanonicalName], _closure.Ledger.CallableMethods.Keys);
        Assert.Contains(type, _closure.Ledger.Types);
        Assert.Equal(invoke ? [] : ["Called"], _closure.Ledger.Pending.Select(static pending => pending.Definition.Name));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var kinds = new Kinds(DelegateMethodKind.None);
        Assert.Throws<ArgumentNullException>("inner", () => new RunningDelegateRootSeeder(null!, kinds));
        Assert.Throws<ArgumentNullException>("delegateMethods", () => new RunningDelegateRootSeeder(new Inner(), null!));
        Assert.Throws<ArgumentNullException>("session", () => new RunningDelegateRootSeeder(new Inner(), kinds).Seed(null!, null, ReachabilityRoots.Empty, []));
        Assert.Throws<ArgumentNullException>("roots", () => new RunningDelegateRootSeeder(new Inner(), kinds).Seed(_closure.Session, null, null!, []));
    }

    private sealed class Kinds(DelegateMethodKind kind) : IDelegateMethodClassifier
    {
        public DelegateMethodKind Classify(MethodInstanceModel method) => kind;
    }

    private sealed class Inner : IReachabilityRootSeeder
    {
        public void Seed(ReachabilitySession session, MethodDefinitionModel? entryPoint, ReachabilityRoots roots, IReadOnlyList<ProgramExport> exports)
        {
        }
    }
}
