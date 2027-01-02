// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests;

// The closure builds after the first replay its admissions. A reduction rewrites bodies, and inlining after it can
// move a callee's call into its caller: a method keeps its calls' admissions call by call only where its gated calls
// (offset and declaration) are exactly the first build's. Otherwise each call takes what the first build admitted at the
// calls of its declaration in the method and the methods it copies in, and where those cannot cover it, its slot use's
// union.
public sealed class ClosureReceiverFlowReplayTests
{
    private static readonly CliTypeIdentity Sequence = CliTypeIdentity.Named(new("Test"), "Test", "Seq", false);
    private static readonly CliTypeIdentity ArraySeq = CliTypeIdentity.Named(new("Test"), "Test", "ArraySeq", false);
    private static readonly CliTypeIdentity ListSeq = CliTypeIdentity.Named(new("Test"), "Test", "ListSeq", false);
    private static readonly MethodInstanceModel MapToString = Map(CliTypeIdentity.Named(new("Test"), "Test", "Text", false));
    private static readonly MethodInstanceModel MapToNumber = Map(CliTypeIdentity.Named(new("Test"), "Test", "Number", false));
    // A key an inlined body's call carries: its call's key and the callee's own.
    private static readonly long Inlined = CallSites.Inlined(CallSites.Decoded(5), CallSites.Decoded(31));

    // The first build: Caller maps to text at 20 (array receivers) and to numbers at 31 (list receivers). Its slot uses
    // hold what their calls admitted, as a first build's do.
    private static ClosureReceiverFlow.Admissions FirstBuild() => new(
        new Dictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, HashSet<FlowBound> Bounds)>
        {
            [new(CilOperation.CallVirtual, MapToString.CanonicalName)] = ([ArraySeq, Sequence], []),
            [new(CilOperation.CallVirtual, MapToNumber.CanonicalName)] = ([ListSeq], []),
        },
        new Dictionary<string, ClosureReceiverFlow.MethodCalls>
        {
            ["Caller"] = new(
                [(20, MapToString.CanonicalName), (31, MapToNumber.CanonicalName)],
                new Dictionary<string, ReceiverFlowAdmission>
                {
                    ["Caller@20"] = new([ArraySeq], Bounded: false),
                    ["Caller@31"] = new([ListSeq], Bounded: false),
                },
                Declarations: new Dictionary<string, ImmutableArray<string>>
                {
                    [MapToString.CanonicalName] = ["Caller@20"],
                    [MapToNumber.CanonicalName] = ["Caller@31"],
                }),
            // A method Caller copied in at one call in the first build, and calls at another: what reached its own call
            // came from every caller.
            ["Copied"] = new(
                [(5, MapToString.CanonicalName)],
                new Dictionary<string, ReceiverFlowAdmission> { ["Copied@5"] = new([Sequence], Bounded: false) },
                Declarations: new Dictionary<string, ImmutableArray<string>> { [MapToString.CanonicalName] = ["Copied@5"] }),
        });

    [Fact]
    public void AMethodWhoseGatedCallsAreUnchangedKeepsEachCallsAdmission()
    {
        var ledger = new ReachabilityLedger();
        ledger.DispatchDeclarations.Add("Caller@20", Call("Caller", 20, MapToString));
        ledger.DispatchDeclarations.Add("Caller@31", Call("Caller", 31, MapToNumber));
        ledger.DispatchDeclarations.Add("Caller@40", Call("Caller", 40, MapToString, CilOperation.Call));
        ledger.DispatchDeclarations.Add("Other@20", Call("Other", 20, MapToString));

        var sites = ClosureReceiverFlow.Replay(FirstBuild(), static (_, _) => false, ledger, ReceiverFlowDispatchPolicy.EveryVirtualCall, SharedReceiverExpansions.Create(verifies: true)).SiteAdmissions();

        Assert.Equal([ArraySeq], sites["Caller@20"].Receivers);
        Assert.Equal([ListSeq], sites["Caller@31"].Receivers);
        Assert.False(sites.ContainsKey("Caller@40"), "a direct call took a generic virtual admission");
        Assert.False(sites.ContainsKey("Other@20"), "a method the first build did not record took an admission");
    }

    // A reduction that moved, removed or folded calls leaves each remaining call one of the first build's calls of its
    // declaration: it takes their admissions, whatever its offset now.
    [Theory]
    [InlineData("moved")]
    [InlineData("removed")]
    public void AMethodWhoseCallsChangedTakesItsDeclarationsAdmissions(string change)
    {
        var ledger = new ReachabilityLedger();
        if (change == "moved")
        {
            // A reduction removed code before the calls: the text call now sits where the number call was.
            ledger.DispatchDeclarations.Add("Caller@20", Call("Caller", 20, MapToNumber));
            ledger.DispatchDeclarations.Add("Caller@9", Call("Caller", 9, MapToString));
        }
        else
        {
            ledger.DispatchDeclarations.Add("Caller@20", Call("Caller", 20, MapToString));
        }

        var sites = ClosureReceiverFlow.Replay(FirstBuild(), static (_, _) => false, ledger, ReceiverFlowDispatchPolicy.EveryVirtualCall, SharedReceiverExpansions.Create(verifies: true)).SiteAdmissions();

        if (change == "moved")
        {
            Assert.Equal([ArraySeq], sites["Caller@9"].Receivers);
            Assert.Equal([ListSeq], sites["Caller@20"].Receivers);
        }
        else
        {
            Assert.Equal([ArraySeq], Assert.Single(sites).Value.Receivers);
        }
        Assert.All(sites.Values, static admission => Assert.False(admission.Bounded));
    }

    // Two calls of one declaration on different receivers, each passing its own constant. A reduction renumbers the
    // body (a folded constant return two bytes longer than its call), so its calls are no longer the first build's by
    // offset, but each keeps its call-site key and takes its own first-build admission. The declaration's union would
    // let the list call reach the array type's override, which the constant-argument reduction had specialized for what
    // the array call passes. A call whose key the first build did not record, or recorded for a declaration it does
    // not stand for, takes the declaration's union. So does a call an inlined body brings, once a build optimized the
    // body again: copies of one call can be inlined in one build and kept in another, so its key may have been recorded
    // for another copy's receivers. A body only reductions rewrote was not inlined into again, and its inlined calls
    // keep their keys' admissions as its own calls do.
    [Theory]
    [InlineData("kept")]
    [InlineData("unrecorded")]
    [InlineData("other declaration")]
    [InlineData("inlined")]
    [InlineData("inlined, optimized again")]
    [InlineData("inlined, optimized earlier")]
    public void ARenumberedBodysCallsKeepTheirOwnAdmissionsByCallSite(string keys)
    {
        var first = new ClosureReceiverFlow.Admissions(
            new Dictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, HashSet<FlowBound> Bounds)>(),
            new Dictionary<string, ClosureReceiverFlow.MethodCalls>
            {
                ["Caller"] = new(
                    [(20, MapToString.CanonicalName), (31, MapToString.CanonicalName), (40, MapToNumber.CanonicalName)],
                    new Dictionary<string, ReceiverFlowAdmission>
                    {
                        ["Caller@20"] = new([ArraySeq], Bounded: false),
                        ["Caller@31"] = new([ListSeq], Bounded: false),
                        ["Caller@40"] = new([Sequence], Bounded: false),
                    },
                    Declarations: new Dictionary<string, ImmutableArray<string>>
                    {
                        [MapToString.CanonicalName] = ["Caller@20", "Caller@31"],
                        [MapToNumber.CanonicalName] = ["Caller@40"],
                    },
                    CallSites: new Dictionary<long, ImmutableArray<(string Site, string Declaration)>>
                    {
                        [CallSites.Decoded(20)] = [("Caller@20", MapToString.CanonicalName)],
                        [CallSites.Decoded(31)] = [("Caller@31", MapToString.CanonicalName)],
                        [CallSites.Decoded(40)] = [("Caller@40", MapToNumber.CanonicalName)],
                        [Inlined] = [("Caller@31", MapToString.CanonicalName)],
                    }),
            });
        var ledger = new ReachabilityLedger();
        ledger.DispatchDeclarations.Add("Caller@22", Call("Caller", 22, MapToString) with
        {
            CallSite = keys == "other declaration" ? CallSites.Decoded(40) : CallSites.Decoded(20),
        });
        ledger.DispatchDeclarations.Add("Caller@33", Call("Caller", 33, MapToString) with
        {
            CallSite = keys switch
            {
                "unrecorded" => CallSites.Decoded(77),
                "inlined" or "inlined, optimized again" or "inlined, optimized earlier" => Inlined,
                _ => CallSites.Decoded(31),
            },
        });
        if (keys == "inlined, optimized again") ledger.OptimizedAgain.Add("Caller");

        var sites = ClosureReceiverFlow.Replay(first, static (_, _) => false, ledger,
            ReceiverFlowDispatchPolicy.EveryVirtualCall, SharedReceiverExpansions.Create(verifies: true),
            optimizedEarlier: keys == "inlined, optimized earlier" ? new HashSet<string>(StringComparer.Ordinal) { "Caller" } : null)
            .SiteAdmissions();

        HashSet<CliTypeIdentity> union = [ArraySeq, ListSeq];
        switch (keys)
        {
            case "kept" or "inlined":
                Assert.Equal([ArraySeq], sites["Caller@22"].Receivers);
                Assert.Equal([ListSeq], sites["Caller@33"].Receivers);
                break;
            case "unrecorded" or "inlined, optimized again" or "inlined, optimized earlier":
                Assert.Equal([ArraySeq], sites["Caller@22"].Receivers);
                Assert.Equal(union, sites["Caller@33"].Receivers);
                break;
            default:
                Assert.Equal(union, sites["Caller@22"].Receivers);
                Assert.Equal([ListSeq], sites["Caller@33"].Receivers);
                break;
        }
        Assert.All(sites.Values, static admission => Assert.False(admission.Bounded));
    }

    // Where the first build's record cannot answer for a call's key, the call takes the declaration's union: a record
    // made without keys, or one whose calls with the key include a copy that had no admission. A record without its
    // calls by declaration still answers by key, and leaves a call it cannot answer for without an admission (its slot
    // use's union).
    [Theory]
    [InlineData("record without keys")]
    [InlineData("copy without admission")]
    [InlineData("record without declarations")]
    public void ARenumberedBodysKeyedCallTakesTheUnionWhereItsRecordCannotAnswer(string record)
    {
        var keys = record switch
        {
            "record without keys" => null,
            "copy without admission" => new Dictionary<long, ImmutableArray<(string Site, string Declaration)>>
            {
                [CallSites.Decoded(20)] = [("Caller@20", MapToString.CanonicalName), ("Caller@25", MapToString.CanonicalName)],
                [CallSites.Decoded(31)] = [("Caller@31", MapToString.CanonicalName)],
            },
            _ => new Dictionary<long, ImmutableArray<(string Site, string Declaration)>>
            {
                [CallSites.Decoded(20)] = [("Caller@20", MapToString.CanonicalName)],
                [CallSites.Decoded(31)] = [("Caller@31", MapToString.CanonicalName)],
            },
        };
        var first = new ClosureReceiverFlow.Admissions(
            new Dictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, HashSet<FlowBound> Bounds)>(),
            new Dictionary<string, ClosureReceiverFlow.MethodCalls>
            {
                ["Caller"] = new(
                    [(20, MapToString.CanonicalName), (31, MapToString.CanonicalName)],
                    new Dictionary<string, ReceiverFlowAdmission>
                    {
                        ["Caller@20"] = new([ArraySeq], Bounded: false),
                        ["Caller@31"] = new([ListSeq], Bounded: false),
                    },
                    Declarations: record == "record without declarations"
                        ? null
                        : new Dictionary<string, ImmutableArray<string>>
                        {
                            [MapToString.CanonicalName] = ["Caller@20", "Caller@31"],
                        },
                    CallSites: keys),
            });
        var ledger = new ReachabilityLedger();
        ledger.DispatchDeclarations.Add("Caller@22", Call("Caller", 22, MapToString) with { CallSite = CallSites.Decoded(20) });
        ledger.DispatchDeclarations.Add("Caller@40", Call("Caller", 40, MapToString));

        var sites = ClosureReceiverFlow.Replay(first, static (_, _) => false, ledger,
            ReceiverFlowDispatchPolicy.EveryVirtualCall, SharedReceiverExpansions.Create(verifies: true)).SiteAdmissions();

        HashSet<CliTypeIdentity> union = [ArraySeq, ListSeq];
        if (record == "record without declarations")
        {
            Assert.Equal([ArraySeq], sites["Caller@22"].Receivers);
            Assert.False(sites.ContainsKey("Caller@40"), "a call without a key took an admission from a record without declarations");
        }
        else
        {
            Assert.Equal(union, sites["Caller@22"].Receivers);
            Assert.Equal(union, sites["Caller@40"].Receivers);
        }
    }

    // A bounded admission whose bounds the record does not hold is replayed as it was recorded, whether a call takes it
    // by its key or in its declaration's union.
    [Fact]
    public void ABoundedAdmissionWithoutRecordedBoundsIsReplayedAsRecorded()
    {
        var first = new ClosureReceiverFlow.Admissions(
            new Dictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, HashSet<FlowBound> Bounds)>(),
            new Dictionary<string, ClosureReceiverFlow.MethodCalls>
            {
                ["Caller"] = new(
                    [(20, MapToString.CanonicalName), (31, MapToString.CanonicalName)],
                    new Dictionary<string, ReceiverFlowAdmission>
                    {
                        ["Caller@20"] = new([ArraySeq], Bounded: true),
                        ["Caller@31"] = new([ListSeq], Bounded: false),
                    },
                    Declarations: new Dictionary<string, ImmutableArray<string>>
                    {
                        [MapToString.CanonicalName] = ["Caller@20", "Caller@31"],
                    },
                    CallSites: new Dictionary<long, ImmutableArray<(string Site, string Declaration)>>
                    {
                        [CallSites.Decoded(20)] = [("Caller@20", MapToString.CanonicalName)],
                    }),
            });
        var ledger = new ReachabilityLedger();
        ledger.DispatchDeclarations.Add("Caller@22", Call("Caller", 22, MapToString) with { CallSite = CallSites.Decoded(20) });
        ledger.DispatchDeclarations.Add("Caller@40", Call("Caller", 40, MapToString));

        var sites = ClosureReceiverFlow.Replay(first, static (_, _) => false, ledger,
            ReceiverFlowDispatchPolicy.EveryVirtualCall, SharedReceiverExpansions.Create(verifies: true)).SiteAdmissions();

        Assert.Equal([ArraySeq], sites["Caller@22"].Receivers);
        Assert.True(sites["Caller@22"].Bounded);
        Assert.Equal([ArraySeq, ListSeq], sites["Caller@40"].Receivers.OrderBy(static type => type.CanonicalName, StringComparer.Ordinal));
        Assert.True(sites["Caller@40"].Bounded);
    }

    // A bounded call that keeps its key expands its own first-build bounds over the replayed build's targets; the other
    // call of its declaration keeps its own unbounded receivers rather than the bounded call's expansion.
    [Fact]
    public void ARenumberedBodysBoundedCallExpandsItsOwnBoundsByCallSite()
    {
        var bound = FlowBound.Of(Sequence, "exception handler entry");
        var first = new ClosureReceiverFlow.Admissions(
            new Dictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, HashSet<FlowBound> Bounds)>(),
            new Dictionary<string, ClosureReceiverFlow.MethodCalls>
            {
                ["Caller"] = new(
                    [(20, MapToString.CanonicalName), (31, MapToString.CanonicalName)],
                    new Dictionary<string, ReceiverFlowAdmission>
                    {
                        ["Caller@20"] = new([ArraySeq], Bounded: true),
                        ["Caller@31"] = new([ListSeq], Bounded: false),
                    },
                    new Dictionary<string, IReadOnlyList<FlowBound>> { ["Caller@20"] = [bound] },
                    new Dictionary<string, ImmutableArray<string>> { [MapToString.CanonicalName] = ["Caller@20", "Caller@31"] },
                    new Dictionary<long, ImmutableArray<(string Site, string Declaration)>>
                    {
                        [CallSites.Decoded(20)] = [("Caller@20", MapToString.CanonicalName)],
                        [CallSites.Decoded(31)] = [("Caller@31", MapToString.CanonicalName)],
                    }),
            });
        var ledger = new ReachabilityLedger();
        ledger.DispatchDeclarations.Add("Caller@22", Call("Caller", 22, MapToString) with { CallSite = CallSites.Decoded(20) });
        ledger.DispatchDeclarations.Add("Caller@33", Call("Caller", 33, MapToString) with { CallSite = CallSites.Decoded(31) });
        var outside = CliTypeIdentity.Named(new("Test"), "Test", "Unrelated", false);
        var other = CliTypeIdentity.Named(new("Test"), "Test", "OtherSeq", false);
        ledger.DispatchTargets[new DispatchSlot(CilOperation.CallVirtual, MapToString.CanonicalName)] = new()
        {
            [ArraySeq.CanonicalName] = new(ArraySeq, MapToString),
            [ListSeq.CanonicalName] = new(ListSeq, MapToString),
            [other.CanonicalName] = new(other, MapToString),
            [outside.CanonicalName] = new(outside, MapToString),
        };

        var sites = ClosureReceiverFlow.Replay(first, (receiver, within) => receiver != outside && within == bound, ledger,
            ReceiverFlowDispatchPolicy.EveryVirtualCall, SharedReceiverExpansions.Create(verifies: true)).SiteAdmissions();

        Assert.Equal([ArraySeq, ListSeq, other], sites["Caller@22"].Receivers.OrderBy(static type => type.CanonicalName, StringComparer.Ordinal));
        Assert.True(sites["Caller@22"].Bounded);
        Assert.Equal([ListSeq], sites["Caller@33"].Receivers);
        Assert.False(sites["Caller@33"].Bounded);
    }

    // A call of a method the body copies in, at a call that called it in the first build, reaches what that method's own
    // call saw from every caller: the copy's calls take those receivers too, whether the first build's body had copied
    // the method in elsewhere or not. A first-build call of the declaration that had no admission, or a method recorded
    // without its calls by declaration, leaves the calls their slot use's union.
    [Theory]
    [InlineData("copied again")]
    [InlineData("copied anew")]
    [InlineData("unadmitted")]
    [InlineData("unrecorded")]
    public void ACallFromACopiedInMethodTakesWhatThatMethodsCallsSaw(string change)
    {
        var first = FirstBuild();
        var methods = new Dictionary<string, ClosureReceiverFlow.MethodCalls>(first.Methods);
        var ledger = new ReachabilityLedger();
        ledger.DispatchDeclarations.Add("Caller@20", Call("Caller", 20, MapToString));
        ledger.DispatchDeclarations.Add("Caller@31", Call("Caller", 31, MapToNumber));
        ledger.DispatchDeclarations.Add("Caller@44", Call("Caller", 44, MapToString));
        ledger.InlinedMethods["Caller"] = ["Copied"];
        if (change == "copied anew")
        {
            // The first build's body called Copied at 44 rather than copying it in anywhere.
            methods["Caller"] = methods["Caller"] with
            {
                Calls = [.. methods["Caller"].Calls, (44, "direct")],
            };
        }
        if (change == "unadmitted")
            methods["Copied"] = methods["Copied"] with { Sites = new Dictionary<string, ReceiverFlowAdmission>() };
        if (change == "unrecorded") methods["Copied"] = methods["Copied"] with { Declarations = null };

        var sites = ClosureReceiverFlow.Replay(first with { Methods = methods }, static (_, _) => false, ledger,
            ReceiverFlowDispatchPolicy.EveryVirtualCall, SharedReceiverExpansions.Create(verifies: true)).SiteAdmissions();

        if (change is "unadmitted" or "unrecorded")
        {
            Assert.False(sites.ContainsKey("Caller@20"));
            Assert.False(sites.ContainsKey("Caller@44"));
            Assert.Equal(change == "unadmitted", sites.ContainsKey("Caller@31"));
            return;
        }
        foreach (var site in new[] { "Caller@20", "Caller@44" })
        {
            Assert.Equal([ArraySeq, Sequence], sites[site].Receivers.OrderBy(static type => type.CanonicalName, StringComparer.Ordinal));
        }
        Assert.Equal([ListSeq], sites["Caller@31"].Receivers);
    }

    // A call renamed to a sealed type's override (OneMethodCallProgramReducer) stays at its offset and is the first
    // build's call there: the flow still gates it, and it keeps that call's admission. A rename the call no longer shows
    // (a chain that kept another change, or a later rewrite) matches nothing, and nor does a renamed call that is gone.
    // In a body whose calls changed otherwise, a renamed call takes the admissions of the first build's calls of the
    // declaration it was renamed from.
    [Theory]
    [InlineData("renamed", true)]
    [InlineData("not taken", true)]
    [InlineData("renamed again", false)]
    [InlineData("gone", false)]
    [InlineData("renamed and moved", true)]
    public void ACallRenamedToItsOneMethodIsTheFirstBuildsCall(string rename, bool kept)
    {
        var sealedMap = Map(CliTypeIdentity.Named(new("Test"), "Test", "SealedText", false));
        var renames = new RenamedCalls();
        var ledger = new ReachabilityLedger();
        ledger.DispatchDeclarations.Add("Caller@31", Call("Caller", 31, MapToNumber));
        MethodInstanceModel? now = rename switch
        {
            "renamed" => sealedMap,
            "not taken" => MapToString,
            "renamed again" => Map(CliTypeIdentity.Named(new("Test"), "Test", "Again", false)),
            "renamed and moved" => sealedMap,
            _ => null,
        };
        renames.Record("Caller", 20, new("Caller@20", MapToString.CanonicalName, sealedMap.CanonicalName));
        renames.Record("Caller", 20, new("Caller@20", "ignored", "ignored"));
        var offset = rename == "renamed and moved" ? 12 : 20;
        if (now is not null) ledger.DispatchDeclarations.Add($"Caller@{offset}", Call("Caller", offset, now));

        var sites = ClosureReceiverFlow.Replay(FirstBuild(), static (_, _) => false, ledger,
            ReceiverFlowDispatchPolicy.EveryVirtualCall, SharedReceiverExpansions.Create(verifies: true), renames).SiteAdmissions();

        Assert.Equal([ListSeq], sites["Caller@31"].Receivers);
        if (!kept)
        {
            Assert.Single(sites);
            return;
        }
        Assert.Equal([ArraySeq], sites[rename == "renamed and moved" ? "Caller@12" : "Caller@20"].Receivers);
        Assert.Null(renames.Of("Other"));
    }

    // A rewritten body the optimizer ran over again, in this build or an earlier one (a later rewrite starts from the
    // optimized body, and need not ask to be optimized again), replays nothing by offset, even where its gated calls
    // match the first build's: optimizing renumbered it, and a copied-in method's call of the same declaration can sit at
    // one of the first build's offsets. Its calls take their declarations' admissions.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ABodyOptimizedAgainReplaysByDeclarationNeverByOffset(bool inThisBuild)
    {
        var ledger = new ReachabilityLedger();
        ledger.DispatchDeclarations.Add("Caller@20", Call("Caller", 20, MapToString));
        ledger.DispatchDeclarations.Add("Caller@31", Call("Caller", 31, MapToNumber));
        if (inThisBuild) ledger.OptimizedAgain.Add("Caller");

        var sites = ClosureReceiverFlow.Replay(FirstBuild(), static (_, _) => false, ledger,
            ReceiverFlowDispatchPolicy.EveryVirtualCall, SharedReceiverExpansions.Create(verifies: true),
            optimizedEarlier: inThisBuild ? null : new HashSet<string>(StringComparer.Ordinal) { "Caller" })
            .SiteAdmissions();

        Assert.Equal([ArraySeq], sites["Caller@20"].Receivers);
        Assert.Equal([ListSeq], sites["Caller@31"].Receivers);
    }

    // A finalizer calls Dispose(false) on its own type. A reduction folds the event-source checks around the call and the
    // optimizer runs over the body again, moving the call: it keeps its one receiver. Taking the slot use's targets,
    // every type's Dispose(bool) override, it would let a Dispose(bool) specialized for its other callers' true be
    // called with false (the reducer's backstop failed the compile at it).
    [Fact]
    public void AFinalizerOptimizedAgainWithItsCallMovedKeepsItsOneReceiver()
    {
        var finalizer = "OwnStream::Finalize";
        var dispose = Map(CliTypeIdentity.Named(new("Test"), "Test", "Dispose", false));
        var ownStream = CliTypeIdentity.Named(new("Test"), "Test", "OwnStream", false);
        var first = new ClosureReceiverFlow.Admissions(
            new Dictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, HashSet<FlowBound> Bounds)>(),
            new Dictionary<string, ClosureReceiverFlow.MethodCalls>
            {
                [finalizer] = new(
                    [(17, dispose.CanonicalName)],
                    new Dictionary<string, ReceiverFlowAdmission> { [$"{finalizer}@17"] = new([ownStream], Bounded: false) },
                    Declarations: new Dictionary<string, ImmutableArray<string>> { [dispose.CanonicalName] = [$"{finalizer}@17"] }),
            });
        var ledger = new ReachabilityLedger();
        ledger.DispatchDeclarations.Add($"{finalizer}@19", Call(finalizer, 19, dispose));
        ledger.OptimizedAgain.Add(finalizer);
        ledger.InlinedMethods[finalizer] = ["OwnStream::get_Log"];

        var sites = ClosureReceiverFlow.Replay(first, static (_, _) => false, ledger, ReceiverFlowDispatchPolicy.EveryVirtualCall,
            SharedReceiverExpansions.Create(verifies: true)).SiteAdmissions();

        var admission = Assert.Single(sites);
        Assert.Equal($"{finalizer}@19", admission.Key);
        Assert.Equal([ownStream], admission.Value.Receivers);
        Assert.False(admission.Value.Bounded);
    }

    // A method made since the first build from another's body stands in for it: a loop twin is its method's own body,
    // which only the method calls, and a known-argument copy is its method with arguments fixed, which only calls that
    // passed them reach. Its calls take the first build's admissions at the method's calls of their declarations; any
    // other method the first build did not record takes its slot uses' unions.
    [Theory]
    [InlineData("twin")]
    [InlineData("known arguments")]
    [InlineData("twin of known arguments")]
    [InlineData("unrelated")]
    public void AMethodMadeSinceTheFirstBuildTakesTheAdmissionsOfTheMethodItStandsIn(string kind)
    {
        var definition = new MethodDefinitionModel(new EntityKey(ValidationTestData.Assembly, 0x06000005),
            new EntityKey(ValidationTestData.Assembly, 0x02000001), "Work", true, MethodSignatureModel.Create(CliValueKind.Void), 1);
        var owner = CliTypeIdentity.Named(ValidationTestData.Assembly, "", "Unit", false);
        var original = new MethodInstanceModel(definition, owner, [], definition.Signature);
        var copy = original with { KnownArguments = KnownArgumentSet.Of([new(0, KnownNull.Instance)]) };
        var made = kind switch
        {
            "twin" => LoopTwins.Of(original),
            "known arguments" => copy,
            "twin of known arguments" => LoopTwins.Of(copy),
            _ => new MethodInstanceModel(definition with { Key = new(ValidationTestData.Assembly, 0x06000009) }, owner, [],
                definition.Signature),
        };
        var first = new ClosureReceiverFlow.Admissions(
            new Dictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, HashSet<FlowBound> Bounds)>(),
            new Dictionary<string, ClosureReceiverFlow.MethodCalls>
            {
                [original.CanonicalName] = new(
                    [(7, MapToString.CanonicalName)],
                    new Dictionary<string, ReceiverFlowAdmission> { [$"{original.CanonicalName}@7"] = new([ArraySeq], Bounded: false) },
                    Declarations: new Dictionary<string, ImmutableArray<string>>
                    {
                        [MapToString.CanonicalName] = [$"{original.CanonicalName}@7"],
                    }),
            });
        var ledger = new ReachabilityLedger();
        foreach (var method in new[] { original, made })
        {
            var body = ValidationTestData.ManagedMethodBody(
                [new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())], method.Definition, method);
            ledger.AddBody(method, body);
        }
        ledger.DispatchDeclarations.Add($"{made.CanonicalName}@9", Call(made.CanonicalName, 9, MapToString));

        var sites = ClosureReceiverFlow.Replay(first, static (_, _) => false, ledger, ReceiverFlowDispatchPolicy.EveryVirtualCall,
            SharedReceiverExpansions.Create(verifies: true)).SiteAdmissions();

        if (kind == "unrelated")
        {
            Assert.Empty(sites);
            return;
        }
        Assert.Equal([ArraySeq], Assert.Single(sites).Value.Receivers);
    }

    // A loop twin made since the first build compiles its method's IL, but the optimizer inlined into it on its own:
    // a call it has with an inlined key takes the union of its method's calls of the declaration, not what the method's
    // own call with that key admitted. Its own IL's calls still answer by their keys.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AStandInsInlinedCallTakesItsMethodsUnion(bool inlined)
    {
        var definition = new MethodDefinitionModel(new EntityKey(ValidationTestData.Assembly, 0x06000005),
            new EntityKey(ValidationTestData.Assembly, 0x02000001), "Work", true, MethodSignatureModel.Create(CliValueKind.Void), 1);
        var owner = CliTypeIdentity.Named(ValidationTestData.Assembly, "", "Unit", false);
        var original = new MethodInstanceModel(definition, owner, [], definition.Signature);
        var twin = LoopTwins.Of(original);
        var key = inlined ? Inlined : CallSites.Decoded(7);
        var first = new ClosureReceiverFlow.Admissions(
            new Dictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, HashSet<FlowBound> Bounds)>(),
            new Dictionary<string, ClosureReceiverFlow.MethodCalls>
            {
                [original.CanonicalName] = new(
                    [(7, MapToString.CanonicalName), (8, MapToString.CanonicalName)],
                    new Dictionary<string, ReceiverFlowAdmission>
                    {
                        [$"{original.CanonicalName}@7"] = new([ArraySeq], Bounded: false),
                        [$"{original.CanonicalName}@8"] = new([ListSeq], Bounded: false),
                    },
                    Declarations: new Dictionary<string, ImmutableArray<string>>
                    {
                        [MapToString.CanonicalName] = [$"{original.CanonicalName}@7", $"{original.CanonicalName}@8"],
                    },
                    CallSites: new Dictionary<long, ImmutableArray<(string Site, string Declaration)>>
                    {
                        [key] = [($"{original.CanonicalName}@7", MapToString.CanonicalName)],
                    }),
            });
        var ledger = new ReachabilityLedger();
        foreach (var method in new[] { original, twin })
        {
            var body = ValidationTestData.ManagedMethodBody(
                [new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())], method.Definition, method);
            if (method.IsConstructed) ledger.ConstructedMethods.Add(method.CanonicalName, body);
            else ledger.Methods.Add(method.Definition.Key, body);
        }
        ledger.DispatchDeclarations.Add($"{twin.CanonicalName}@9", Call(twin.CanonicalName, 9, MapToString) with { CallSite = key });

        var sites = ClosureReceiverFlow.Replay(first, static (_, _) => false, ledger, ReceiverFlowDispatchPolicy.EveryVirtualCall,
            SharedReceiverExpansions.Create(verifies: true)).SiteAdmissions();

        Assert.Equal(inlined ? [ArraySeq, ListSeq] : [ArraySeq], Assert.Single(sites).Value.Receivers);
    }

    // A bounded call admits every target of its slot use within its bounds. A reduction that reaches new code adds
    // targets after the first build (the IDynamicInterfaceCastable rewrite's helpers allocate the exceptions its dispatch
    // throws into a catch whose exception the flow bounds), so a replay expands the call's bounds again over its own
    // build's targets; a precise call keeps exactly what reached it, and a target outside the bounds stays out.
    [Fact]
    public void AReplayedBoundedCallAdmitsTheTargetsItsBoundsReachInTheReplayedBuild()
    {
        var bound = FlowBound.Of(Sequence, "exception handler entry");
        var admissions = new ClosureReceiverFlow.Admissions(
            new Dictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, HashSet<FlowBound> Bounds)>(),
            new Dictionary<string, ClosureReceiverFlow.MethodCalls>
            {
                ["Caller"] = new(
                    [(20, MapToString.CanonicalName), (31, MapToNumber.CanonicalName)],
                    new Dictionary<string, ReceiverFlowAdmission>
                    {
                        ["Caller@20"] = new([ArraySeq], Bounded: true),
                        ["Caller@31"] = new([ArraySeq], Bounded: false),
                    },
                    new Dictionary<string, IReadOnlyList<FlowBound>> { ["Caller@20"] = [bound] }),
            });
        var ledger = new ReachabilityLedger();
        ledger.DispatchDeclarations.Add("Caller@20", Call("Caller", 20, MapToString));
        ledger.DispatchDeclarations.Add("Caller@31", Call("Caller", 31, MapToNumber));
        var outside = CliTypeIdentity.Named(new("Test"), "Test", "Unrelated", false);
        foreach (var declaration in new[] { MapToString, MapToNumber })
        {
            ledger.DispatchTargets[new DispatchSlot(CilOperation.CallVirtual, declaration.CanonicalName)] = new()
            {
                [ArraySeq.CanonicalName] = new(ArraySeq, declaration),
                [ListSeq.CanonicalName] = new(ListSeq, declaration),
                [outside.CanonicalName] = new(outside, declaration),
            };
        }

        var sites = ClosureReceiverFlow.Replay(admissions, (receiver, within) => receiver != outside && within == bound, ledger,
            ReceiverFlowDispatchPolicy.EveryVirtualCall, SharedReceiverExpansions.Create(verifies: true)).SiteAdmissions();

        Assert.Equal([ArraySeq, ListSeq], sites["Caller@20"].Receivers.OrderBy(static type => type.CanonicalName, StringComparer.Ordinal));
        Assert.True(sites["Caller@20"].Bounded);
        Assert.Equal([ArraySeq], sites["Caller@31"].Receivers);
    }

    [Fact]
    public void ReplayedGateHoldsUnadmittedReceiversOfKnownSlotsAndPassesUnknownSlots()
    {
        var known = new DispatchSlot(CilOperation.CallVirtual, MapToString.CanonicalName);
        var unknown = new DispatchSlot(CilOperation.CallVirtual, MapToNumber.CanonicalName);
        var admissions = new ClosureReceiverFlow.Admissions(
            new Dictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, HashSet<FlowBound> Bounds)>
            {
                [known] = ([ArraySeq], []),
            },
            new Dictionary<string, ClosureReceiverFlow.MethodCalls>());

        var gate = ClosureReceiverFlow.Replay(admissions, static (_, _) => false, new ReachabilityLedger(), ReceiverFlowDispatchPolicy.EveryVirtualCall, SharedReceiverExpansions.Create(verifies: true)).Gate;

        Assert.False(gate.Holds(new(known, Call("Caller", 20, MapToString), ArraySeq)));
        Assert.True(gate.Holds(new(known, Call("Caller", 20, MapToString), ListSeq)));
        Assert.False(gate.Holds(new(unknown, Call("Caller", 31, MapToNumber), ListSeq)));
    }

    // A call the one-method rewrite renamed to a sealed type's override waits at the override's slot use, which the
    // first build may know only from calls that admitted no receiver (a generic instantiation whose value is only ever
    // null): the replayed gate admits there what the first build admitted at the slot use the call named then, so the
    // renamed call's receiver is not held. Unrenamed, the slot use admits nothing.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReplayedGateAdmitsARenamedCallsReceiversAtTheSlotUseItNamesNow(bool renamed)
    {
        var sealedText = CliTypeIdentity.Named(new("Test"), "Test", "SealedText", false);
        var sealedMap = Map(sealedText);
        var overrideSlot = new DispatchSlot(CilOperation.CallVirtual, sealedMap.CanonicalName);
        var first = FirstBuild();
        var slots = new Dictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, HashSet<FlowBound> Bounds)>(first.Slots)
        {
            [overrideSlot] = ([], []),
        };
        var renames = new RenamedCalls();
        if (renamed) renames.Record("Caller", 20, new("Caller@20", MapToString.CanonicalName, sealedMap.CanonicalName));

        var gate = ClosureReceiverFlow.Replay(first with { Slots = slots }, static (_, _) => false, new ReachabilityLedger(),
            ReceiverFlowDispatchPolicy.EveryVirtualCall, SharedReceiverExpansions.Create(verifies: true), renames).Gate;

        Assert.Equal(!renamed, gate.Holds(new(overrideSlot, Call("Caller", 20, sealedMap), ArraySeq)));
    }

    // Every call the rewrite renames had an admission, which a replay takes from the first build's calls of its
    // declaration: a rename from a slot use the first build kept no admission of fails the build.
    [Fact]
    public void ARenameFromASlotUseTheFirstBuildNeverAdmittedAtFailsTheReplay()
    {
        var renames = new RenamedCalls();
        renames.Record("Caller", 20, new("Caller@20", "Unseen", MapToString.CanonicalName));

        var failure = Assert.Throws<InvalidOperationException>(() => ClosureReceiverFlow.Replay(FirstBuild(),
            static (_, _) => false, new ReachabilityLedger(), ReceiverFlowDispatchPolicy.EveryVirtualCall,
            SharedReceiverExpansions.Create(verifies: true), renames));

        Assert.Contains("Caller@20", failure.Message, StringComparison.Ordinal);
    }

    // A replay admits what the first build's flow followed. Once its closure opens a comparison's group the first build
    // left closed, it reaches code that flow never followed: the gate releases what it held, in filing order, and admits
    // every candidate from then on, and each dispatched call takes its slot use's targets. A group of a type the first
    // build opened changes nothing, and a group that opens after the last settle fails the build.
    [Fact]
    public void AReplayThatOpensAGroupTheFirstBuildLeftClosedPassesEveryCandidate()
    {
        var known = new DispatchSlot(CilOperation.CallVirtual, MapToString.CanonicalName);
        var admissions = new ClosureReceiverFlow.Admissions(
            new Dictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, HashSet<FlowBound> Bounds)>
            {
                [known] = ([ArraySeq], []),
            },
            new Dictionary<string, ClosureReceiverFlow.MethodCalls>());
        var closed = CliTypeIdentity.Named(new("Test"), "Test", "Closed", false);
        var openedBefore = CliTypeIdentity.Named(new("Test"), "Test", "OpenedBefore", false);
        var ledger = new ReachabilityLedger();
        var flow = ClosureReceiverFlow.Replay(admissions, static (_, _) => false, ledger,
            ReceiverFlowDispatchPolicy.EveryVirtualCall, SharedReceiverExpansions.Create(verifies: true), closedInFirst: new HashSet<CliTypeIdentity> { closed });
        var held = new DispatchCandidate(known, Call("Caller", 20, MapToString), ListSeq);
        Assert.True(flow.Gate.Holds(held));

        var switches = ledger.TypeSwitches;
        var analyses = new[]
        {
            NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport.MethodAnalysis(1,
                NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport.Group(openedBefore)),
            NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport.MethodAnalysis(2,
                NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport.Group(closed)),
        };
        foreach (var analysis in analyses) switches.File(analysis);
        switches.Open(switches.Methods[analyses[0].Method.CanonicalName], 0);
        Assert.Equal(0, flow.Settle());
        Assert.Empty(ledger.PendingDispatches);

        switches.Open(switches.Methods[analyses[1].Method.CanonicalName], 0);
        var late = Assert.Throws<InvalidOperationException>(() => flow.SiteAdmissions());
        Assert.Contains("the first build left closed after its receiver flow last settled", late.Message, StringComparison.Ordinal);

        Assert.Equal(1, flow.Settle());
        Assert.Equal((known, MapToString.CanonicalName, ListSeq),
            (ledger.PendingDispatches.Peek().Slot, ledger.PendingDispatches.Peek().Declaration.Declaration.CanonicalName,
                ledger.PendingDispatches.Peek().Receiver));
        Assert.False(flow.Gate.Holds(new(known, Call("Caller", 31, MapToString), Sequence)));
        Assert.Equal(0, flow.Settle());
        Assert.Empty(flow.SiteAdmissions());
    }

    // Every virtual call waits for the flow under EveryVirtualCall; under GenericVirtualCalls only one with method
    // arguments does, and a plain virtual or interface call keeps its targets by type.
    [Theory]
    [InlineData(ReceiverFlowDispatchPolicy.GenericVirtualCalls, false)]
    [InlineData(ReceiverFlowDispatchPolicy.EveryVirtualCall, true)]
    public void ThePolicyNamesWhichVirtualCallsTheFlowGates(ReceiverFlowDispatchPolicy policy, bool gatesPlainCalls)
    {
        var plain = new MethodInstanceModel(
            new(new(new("Test"), 0x06000002), new EntityKey(new("Test"), 0x02000001), "Count", false, null!, 0)
            {
                IsVirtual = true,
            },
            Sequence, [], null!);

        Assert.True(ReceiverFlowDispatchGate.Gates(policy, CilOperation.CallVirtual, MapToString, null));
        Assert.Equal(gatesPlainCalls, ReceiverFlowDispatchGate.Gates(policy, CilOperation.CallVirtual, plain, null));
        Assert.False(ReceiverFlowDispatchGate.Gates(policy, CilOperation.Call, MapToString, null));
    }

    // Under NoCall not even one with method arguments does, and there is no flow to run.
    [Fact]
    public void AProgramWhoseCallsAllGoByTypeHasNothingToSettleOrAdmit()
    {
        var flow = new NoReceiverFlowFactory().Create(null!, null, [], ReachabilityRoots.Empty);

        Assert.False(ReceiverFlowDispatchGate.Gates(ReceiverFlowDispatchPolicy.NoCall, CilOperation.CallVirtual, MapToString, null));
        Assert.False(flow.Gate.Holds(new(new(CilOperation.CallVirtual, MapToString.CanonicalName), Call("Caller", 31, MapToString), ListSeq)));
        Assert.Equal(0, flow.Settle());
        Assert.Empty(flow.SiteAdmissions());
        Assert.Empty(flow.Admitted().Methods);
    }

    // The gate delays a slot use's candidates and must not reorder them: it releases them in the order the closure
    // filed them, across slot uses, as type-based dispatch queues them. The generic cycle cutoff counts on that order.
    [Fact]
    public void TheGateReleasesCandidatesInTheOrderTheClosureFiledThem()
    {
        var gate = new ReceiverFlowDispatchGate(static (_, _) => false, ReceiverFlowDispatchPolicy.EveryVirtualCall);
        var text = new DispatchSlot(CilOperation.CallVirtual, MapToString.CanonicalName);
        var number = new DispatchSlot(CilOperation.CallVirtual, MapToNumber.CanonicalName);
        Assert.True(gate.Holds(new(number, Call("Caller", 31, MapToNumber), ListSeq)));
        Assert.True(gate.Holds(new(text, Call("Caller", 20, MapToString), ListSeq)));
        Assert.True(gate.Holds(new(text, Call("Caller", 20, MapToString), ArraySeq)));
        Assert.True(gate.Holds(new(number, Call("Caller", 31, MapToNumber), ArraySeq)));

        var texts = gate.Admit(text, [ArraySeq, ListSeq], []);
        var numbers = gate.Admit(number, [ArraySeq, ListSeq], []);

        // By name ArraySeq comes first.
        Assert.Equal([ListSeq, ArraySeq], texts.Select(static item => item.Candidate.Receiver));
        Assert.Equal([ListSeq, ArraySeq], numbers.Select(static item => item.Candidate.Receiver));
        Assert.Equal([(number, ListSeq), (text, ListSeq), (text, ArraySeq), (number, ArraySeq)],
            texts.Concat(numbers).OrderBy(static item => item.Order)
                .Select(static item => (item.Candidate.Slot, item.Candidate.Receiver)));
    }

    private static MethodInstanceModel Map(CliTypeIdentity result) => new(
        new(new(new("Test"), 0x06000001), new EntityKey(new("Test"), 0x02000001), "Map", false, null!, 1)
        {
            IsVirtual = true,
        },
        Sequence, [result], null!);

    // A call of a method that is not virtual, or is final, has one target whatever reaches it, so the flow does not
    // gate it; a virtual one, generic or not, waits for the flow.
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public void TheFlowGatesOnlyCallsWhoseTargetDependsOnTheReceiver(bool isVirtual, bool isFinal, bool gated)
    {
        var count = new MethodInstanceModel(
            new(new(new("Test"), 0x06000002), new EntityKey(new("Test"), 0x02000001), "Count", false, null!, 0)
            {
                IsVirtual = isVirtual,
                IsFinal = isFinal,
            },
            Sequence, [], null!);

        Assert.Equal(gated, ReceiverFlowDispatchGate.Gates(ReceiverFlowDispatchPolicy.EveryVirtualCall, CilOperation.CallVirtual, count, null));
        // Constrained to a value type, the type picks the implementation.
        Assert.False(ReceiverFlowDispatchGate.Gates(ReceiverFlowDispatchPolicy.EveryVirtualCall, CilOperation.CallVirtual, count,
            CliTypeIdentity.Named(new("Test"), "Test", "Point", true)));
        Assert.False(ReceiverFlowDispatchGate.Gates(ReceiverFlowDispatchPolicy.EveryVirtualCall, CilOperation.Call, count, null));
    }

    // A finished first build keeps what the builds after it replay, not its graph, its gate or its ledger: holding
    // them keeps a whole closure's ledger alive into the next build, beside the program built from its snapshot.
    [Fact]
    public void AFinishedFirstBuildKeepsItsAdmissionsButNotItsLedger()
    {
        var (flow, ledger) = StartFirstBuild();
        Assert.Throws<InvalidOperationException>(flow.Admitted);

        flow.SiteAdmissions();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(ledger.IsAlive, "the finished first build still holds its ledger");
        Assert.NotNull(flow.Admitted());
        Assert.Throws<InvalidOperationException>(() => flow.Gate);
        // A finished build settles nothing more and gives the sites it finished with.
        Assert.Equal(0, flow.Settle());
        Assert.Same(flow.SiteAdmissions(), flow.SiteAdmissions());
    }

    // A body the ledger holds but AddBody never named would never be read: the flow takes in only the bodies BodyOrder
    // names since its last look. Its view of the ledger refuses that state, whichever map the body was put in, rather
    // than let a flow settle without it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABodyTheLedgerHoldsButAddBodyNeverNamedIsRefused(bool constructed)
    {
        var ledger = new ReachabilityLedger();
        var named = NetWasm.Compiler.Tests.Analysis.Constants.ConstantArgumentProgramReducerTests.Managed();
        ledger.AddBody(named.Method, named);
        if (constructed) ledger.ConstructedMethods.Add("Unnamed", named);
        else ledger.Methods.Add(named.Method.Definition.Key with { MetadataToken = named.Method.Definition.Key.MetadataToken + 1 }, named);
        var view = new ReachabilityLedgerFlowView(ledger, null, [], ReachabilityRoots.Empty);

        var error = Assert.Throws<InvalidOperationException>(() => view.Bodies.ToList());
        Assert.Equal("The ledger holds 2 method bodies, 1 of them added through AddBody.", error.Message);
        Assert.Throws<InvalidOperationException>(() => view.MethodBodies.TryGetValue(named.Method.CanonicalName, out _));
    }

    // A qualification build (the receiver flow audit) fails where the closure compiled a method the flow did not reach,
    // so each such path gets modeled; it audits only where the flow gates every virtual call. Any other build has the
    // flow apply that method and settles again.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnAuditedBuildFailsOnAMethodTheFlowDidNotReach(bool audited)
    {
        var ledger = new ReachabilityLedger();
        var body = NetWasm.Compiler.Tests.Analysis.Constants.ConstantArgumentProgramReducerTests.Managed();
        ledger.AddBody(body.Method, body);
        var flow = new ClosureReceiverFlow(Services(new NoIntrinsics()), ledger, null, [], ReachabilityRoots.Empty,
            ReceiverFlowDispatchPolicy.EveryVirtualCall, failOnUnreachedBodies: audited, IgnoredReceiverFlowSummaries.Instance,
            SharedReceiverExpansions.Create(verifies: true));

        if (!audited)
        {
            Assert.Equal(0, flow.Settle());
            return;
        }
        var error = Assert.Throws<CompilerException>(() => flow.Settle());

        Assert.Contains("the closure compiled 1 methods the flow did not reach", error.Message, StringComparison.Ordinal);
        Assert.Contains(body.Method.CanonicalName, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsAMissingLedgerExpansionsExportsOrRoots()
    {
        var ledger = new ReachabilityLedger();
        Assert.Throws<ArgumentNullException>(() => new ClosureReceiverFlow(Services(), null!, null, [], ReachabilityRoots.Empty,
            ReceiverFlowDispatchPolicy.EveryVirtualCall, failOnUnreachedBodies: false, IgnoredReceiverFlowSummaries.Instance,
            SharedReceiverExpansions.Create(verifies: true)));
        Assert.Throws<ArgumentNullException>("expansions", () => new ClosureReceiverFlow(Services(), ledger, null, [], ReachabilityRoots.Empty,
            ReceiverFlowDispatchPolicy.EveryVirtualCall, failOnUnreachedBodies: false, IgnoredReceiverFlowSummaries.Instance, null!));
        Assert.Throws<ArgumentNullException>(() => new ReachabilityLedgerFlowView(null!, null, [], ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>(() => new ReachabilityLedgerFlowView(ledger, null, null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>(() => new ReachabilityLedgerFlowView(ledger, null, [], null!));
    }

    // A call the ledger, or the finished program, holds no site for has no targets in the view.
    [Fact]
    public void TheViewHasNoTargetsForACallTheLedgerDoesNotDeclare()
    {
        var view = new ReachabilityLedgerFlowView(new ReachabilityLedger(), null, [], ReachabilityRoots.Empty);
        var program = new ReachableProgramFlowView(NetWasm.Compiler.Tests.Analysis.Constants.ConstantArgumentProgramReducerTests.Program(
            NetWasm.Compiler.Tests.Analysis.Constants.ConstantArgumentProgramReducerTests.Managed()), ReachabilityRoots.Empty);

        Assert.False(view.DispatchTargets.TryGetValue("Caller@00000001", out _));
        Assert.False(program.DispatchTargets.TryGetValue("Caller@00000001", out _));
    }

    // A release passes on only what each gated call gained since the last (ReceiverFlowEngine.TakeGrowth). With the
    // compile's VerifyRoundReuse, what the releases passed on is checked against every gated call's whole admission,
    // which includes a slot use whose calls admitted nothing yet: a replay's gate holds a known slot use's candidates
    // and passes an unknown one's, so that slot use must be known.
    [Fact]
    public void ReleasesPassOnEverySlotUseTheirCallsAdmittedAtEmptyOnesIncluded()
    {
        var (admissions, passed) = PassedOn();

        ClosureReceiverFlow.VerifyPassedOn(passed, admissions);

        passed.Remove(new DispatchSlot(CilOperation.CallVirtual, MapToNumber.CanonicalName));
        var error = Assert.Throws<InvalidOperationException>(() => ClosureReceiverFlow.VerifyPassedOn(passed, admissions));
        Assert.Contains("passed on 1 slot uses where its gated calls admitted at 2", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("receiver")]
    [InlineData("bound")]
    [InlineData("bound count")]
    [InlineData("slot")]
    public void AReleaseThatPassedOnOtherThanItsCallsAdmittedFailsTheVerifiedBuild(string differs)
    {
        var (admissions, passed) = PassedOn();
        var mapToString = new DispatchSlot(CilOperation.CallVirtual, MapToString.CanonicalName);
        var other = FlowBound.Of(ArraySeq, "another bound");
        var bound = Assert.Single(passed[mapToString].Bounds);
        switch (differs)
        {
            case "receiver":
                passed[mapToString] = ([ArraySeq], [bound]);
                break;
            case "bound":
                passed[mapToString] = ([ListSeq, ArraySeq], [other]);
                break;
            case "bound count":
                passed[mapToString] = ([ListSeq, ArraySeq], [bound, other]);
                break;
            default:
                var mapToNumber = new DispatchSlot(CilOperation.CallVirtual, MapToNumber.CanonicalName);
                passed.Remove(mapToNumber);
                passed.Add(new DispatchSlot(CilOperation.Call, MapToNumber.CanonicalName), ([], []));
                break;
        }

        var error = Assert.Throws<InvalidOperationException>(() => ClosureReceiverFlow.VerifyPassedOn(passed, admissions));

        Assert.Contains("passed on other receivers or bounds than its gated calls admitted at", error.Message, StringComparison.Ordinal);
    }

    // The gate checks a candidate when the closure files it and releases it when a release passes on what admits it,
    // so a release that skipped a slot use that gained would leave a candidate held that the gate admits: the verified
    // build fails on that.
    [Fact]
    public void AGateHoldingACandidateItAdmitsFailsTheVerifiedBuild()
    {
        var slot = new DispatchSlot(CilOperation.CallVirtual, MapToString.CanonicalName);
        var within = false;
        var gate = new ReceiverFlowDispatchGate((_, _) => within, ReceiverFlowDispatchPolicy.EveryVirtualCall);
        gate.Admit(slot, [], [FlowBound.Of(Sequence, "unfollowed")]);
        Assert.True(gate.Holds(new(slot, Call("Caller", 20, MapToString), ArraySeq)));

        gate.VerifyHoldsNoneAdmitted();
        within = true;
        var error = Assert.Throws<InvalidOperationException>(gate.VerifyHoldsNoneAdmitted);

        Assert.Contains($"holds a candidate it admits: {ArraySeq.CanonicalName}", error.Message, StringComparison.Ordinal);
    }

    // Each call that nothing followed gains a bound of its own; at one slot use those of the same types admit the same
    // receivers, so the gate asks once for them all, however many calls gained them.
    [Fact]
    public void TheGateAsksOnceForTheBoundsOfTheSameTypes()
    {
        var slot = new DispatchSlot(CilOperation.CallVirtual, MapToString.CanonicalName);
        var asked = 0;
        var gate = new ReceiverFlowDispatchGate((_, _) =>
        {
            asked++;
            return false;
        }, ReceiverFlowDispatchPolicy.EveryVirtualCall);
        gate.Admit(slot, [], [FlowBound.Of(Sequence, "one call"), FlowBound.Of(Sequence, "another")]);
        gate.Admit(slot, [], [FlowBound.Of(Sequence, "a third")]);

        Assert.True(gate.Holds(new(slot, Call("Caller", 20, MapToString), ArraySeq)));

        Assert.Equal(1, asked);
    }

    // Two slot uses: one whose calls admitted receivers and a bound, one whose call admitted nothing yet.
    private static ((string Site, DispatchSlot Slot, IReadOnlySet<CliTypeIdentity> Receivers, IReadOnlyList<FlowBound> Bounds)[] Admissions,
        Dictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, HashSet<FlowBound> Bounds)> Passed) PassedOn()
    {
        var mapToString = new DispatchSlot(CilOperation.CallVirtual, MapToString.CanonicalName);
        var mapToNumber = new DispatchSlot(CilOperation.CallVirtual, MapToNumber.CanonicalName);
        var bound = FlowBound.Of(Sequence, "unfollowed");
        return (
            [
                ("Caller@20", mapToString, new HashSet<CliTypeIdentity> { ArraySeq }, []),
                ("Caller@31", mapToString, new HashSet<CliTypeIdentity> { ListSeq }, [bound]),
                ("Caller@40", mapToNumber, new HashSet<CliTypeIdentity>(), []),
            ],
            new Dictionary<DispatchSlot, (HashSet<CliTypeIdentity> Receivers, HashSet<FlowBound> Bounds)>
            {
                [mapToString] = ([ListSeq, ArraySeq], [bound]),
                [mapToNumber] = ([], []),
            });
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (ClosureReceiverFlow Flow, WeakReference Ledger) StartFirstBuild()
    {
        var ledger = new ReachabilityLedger();
        var flow = new ClosureReceiverFlow(Services(), ledger, null, [], ReachabilityRoots.Empty,
            ReceiverFlowDispatchPolicy.EveryVirtualCall, failOnUnreachedBodies: false, IgnoredReceiverFlowSummaries.Instance,
            SharedReceiverExpansions.Create(verifies: true));
        return (flow, new WeakReference(ledger));
    }

    private static ReceiverFlowServices Services(IRuntimeIntrinsicRegistry? intrinsics = null) => new(
        new ReceiverFlowBatchSummarizerFactory(new ReceiverFlowSummarizerFactory(Unused<ICalledMethodResolver>(),
            Unused<ITypeOperandResolver>(), Unused<IFieldRepository>(), Unused<IDelegateTypeRecognizer>(), Unused<IDispatchSiteKeyBuilder>(), Unused<IRuntimeWrittenFields>(),
            Unused<IReflectionObjectBounds>(), Unused<ITypeIdentityResolver>(), Unused<IReceiverFlowInlineArrays>(), Unused<IPlacedReferenceReader>())),
        Unused<IAddressCallClassifier>(), Unused<IDelegateTypeRecognizer>(), Unused<ITypeRelationshipClassifier>(),
        Unused<ITypeRelationshipKeyResolver>(), intrinsics ?? Unused<IRuntimeIntrinsicRegistry>(), new TypeNumbering(), Unused<IRetypedReferenceClassifier>(), Unused<IReceiverFlowFieldLayouts>(),
        Unused<IReceiverFlowBaseTypes>(), new ReceiverFlowArgumentTypeReader(new ArgumentTypeReader()));

    // A build that applies a body asks whether its method is an intrinsic.
    private sealed class NoIntrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return false;
        }
    }

    // A collaborator an empty build never calls.
    private static T Unused<T>() where T : class => DispatchProxy.Create<T, UnexpectedCall>();

    public class UnexpectedCall : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException($"an empty build called {targetMethod?.Name}");
    }

    private static DispatchDeclaration Call(string caller, int offset, MethodInstanceModel declaration,
        CilOperation operation = CilOperation.CallVirtual) => new(caller, offset, declaration, operation);
}
