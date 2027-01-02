// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;
using static ReferenceCallSourceReaderTests;

public sealed class RememberingCallArgumentConstantCollectorTests
{
    private static readonly MethodInstanceModel Caller = Method(1);
    private static readonly MethodInstanceModel Getter = Method(2, isStatic: false, isVirtual: true);
    private static readonly MethodInstanceModel One = Method(3, isStatic: false, isVirtual: true);
    private static readonly MethodInstanceModel Two = Method(4, isStatic: false, isVirtual: true);
    private static readonly MethodInstanceModel Factory = Method(5);

    // The calls are collected again when the body, a site's targets, or whether a call may give null changes.
    [Fact]
    public void ABodysCallsAreCollectedAgainOnlyWhenWhatTheyReadChanges()
    {
        var inner = new Scripted();
        var collector = Remembering(inner);
        var body = Calling();
        var sites = Sites(1, One);
        NonNullCalls NonNull(Dictionary<string, DispatchCallSiteModel> at, params string[] methods) => new(methods.ToHashSet(), at);

        var first = collector.Collect(body, NonNull(sites, One.CanonicalName));

        Assert.Equal(first, collector.Collect(body, NonNull(Sites(1, One), One.CanonicalName, "Another")));
        Assert.Equal(1, inner.Collected);
        collector.Collect(body, NonNull(sites));
        Assert.Equal(2, inner.Collected);
        collector.Collect(body, NonNull(sites, Factory.CanonicalName));
        Assert.Equal(3, inner.Collected);
        collector.Collect(body, NonNull(Sites(1, Two), Factory.CanonicalName));
        Assert.Equal(4, inner.Collected);
        collector.Collect(Calling(), NonNull(Sites(1, Two), Factory.CanonicalName));
        Assert.Equal(5, inner.Collected);
    }

    [Fact]
    public void VerificationCollectsAgainWhatIsKept()
    {
        var call = new ConstantCallEvaluation(Factory, [new ScalarConstant.Int32(3), null]) { ForwardedParameters = [-1, 0], DispatchSite = "site" };
        (ConstantCallEvaluation[] Fresh, bool Fails)[] cases =
        [
            ([call with { Arguments = [new ScalarConstant.Int32(3), null], ForwardedParameters = [-1, 0] }], false),
            ([], true),
            ([call with { Method = One }], true),
            ([call with { DispatchSite = null }], true),
            ([call with { Arguments = [new ScalarConstant.Int32(4), null] }], true),
            ([call with { ForwardedParameters = default }], true),
        ];
        foreach (var (fresh, fails) in cases)
        {
            var collector = Remembering(new Scripted([call], fresh), verifies: true);
            var body = Calling();
            var first = collector.Collect(body, NonNullCalls.None);
            if (fails)
            {
                Assert.Contains(Caller.CanonicalName, Assert.Throws<InvalidOperationException>(
                    () => collector.Collect(body, NonNullCalls.None)).Message, StringComparison.Ordinal);
            }
            else
            {
                Assert.Equal(first, collector.Collect(body, NonNullCalls.None));
            }
        }
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var reader = new ReferenceCallSourceReader(new Calls());
        Assert.Throws<ArgumentNullException>(() => new RememberingCallArgumentConstantCollector(null!, reader));
        Assert.Throws<ArgumentNullException>(() => new RememberingCallArgumentConstantCollector(new Scripted(), null!));
        var collector = Remembering(new Scripted());
        Assert.Throws<ArgumentNullException>(() => collector.Collect(null!, NonNullCalls.None));
        Assert.Throws<ArgumentNullException>(() => collector.Collect(Calling(), null!));
    }

    private static ManagedMethodBody Calling() =>
        Body(Caller, [New(Owner), (CilOperation.CallVirtual, new CilOperand.MethodInstance(Getter)), Pop(), Call(Factory), Ret()]);

    private static RememberingCallArgumentConstantCollector Remembering(ICallArgumentConstantCollector inner, bool verifies = false) =>
        new RememberingCallArgumentConstantCollector(inner, new ReferenceCallSourceReader(new Calls()), verifies);

    // Gives each result in turn, then the last again.
    private sealed class Scripted(params ConstantCallEvaluation[][] results) : ICallArgumentConstantCollector
    {
        public int Collected { get; private set; }

        public ImmutableArray<ConstantCallEvaluation> Collect(ManagedMethodBody method, NonNullCalls nonNull) =>
            results.Length == 0 ? Next([]) : Next(results[Math.Min(Collected, results.Length - 1)]);

        private ImmutableArray<ConstantCallEvaluation> Next(ConstantCallEvaluation[] result)
        {
            Collected++;
            return [.. result];
        }
    }
}
