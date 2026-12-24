// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO.Hashing;
using System.Linq;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

/// <summary>Adds to each analyzed method's contribution what it gives the receiver flow, where the early cutoff reads it.</summary>
internal interface IMethodFlowContributionRecorder
{
    ReachableProgram Record(ReachableProgram program);
}

/// <summary>The presets the early cutoff does not serve, or that dispatch few calls by flow: contributions as they are.</summary>
internal sealed class NoMethodFlowContributions : IMethodFlowContributionRecorder
{
    public ReachableProgram Record(ReachableProgram program) => program ?? throw new ArgumentNullException(nameof(program));
}

/// <summary>
/// With every virtual call dispatched by receiver flow at a preset the early cutoff serves, an edit can change any
/// dispatched call's targets through what it gives the flow, so each analyzed method's contribution also covers its flow
/// fingerprint, and lists the settled program's dispatched calls in offset order, by which the cutoff pairs an edited
/// method's calls with this compile's. The fingerprint is the one the flow engine took as it applied the method's body
/// (summaries); a method the engine never applied is summarized against the settled program's dispatched calls. A program
/// that keeps its items also lists such a method among them, since an edit that calls it would start its flow.
/// </summary>
internal sealed class MethodFlowContributionRecorder(
    IReceiverFlowFingerprintSource summaries,
    IReceiverFlowFingerprinter fingerprints,
    IProgramItemHasher hasher) : IMethodFlowContributionRecorder
{
    private readonly IReceiverFlowFingerprintSource _summaries = summaries ?? throw new ArgumentNullException(nameof(summaries));
    private readonly IReceiverFlowFingerprinter _fingerprints = fingerprints ?? throw new ArgumentNullException(nameof(fingerprints));
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public ReachableProgram Record(ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var bodies = new Dictionary<string, ControlFlow.ManagedMethodBody>(StringComparer.Ordinal);
        foreach (var body in program.Methods.Values) bodies[body.Method.CanonicalName] = body;
        foreach (var (name, body) in program.ConstructedMethods) bodies[name] = body;
        var sitesByCaller = program.DispatchCallSites.Values
            .GroupBy(static site => site.Caller, StringComparer.Ordinal)
            .ToDictionary(
                static group => group.Key,
                static group => group.OrderBy(static site => site.IlOffset)
                    .Select(static site => new FlowSiteRecord(site.IlOffset, site.Declaration.CanonicalName))
                    .ToImmutableArray(),
                StringComparer.Ordinal);
        bool IsDispatchSite(string key) => program.DispatchCallSites.ContainsKey(key);
        var contributions = new Dictionary<string, MethodContribution>(program.MethodContributions, StringComparer.Ordinal);
        var unfollowed = new List<InputFingerprint>();
        foreach (var (name, contribution) in program.MethodContributions)
        {
            if (!bodies.TryGetValue(name, out var body)) continue;
            if (!_summaries.Fingerprints.TryGetValue(name, out var flow))
            {
                flow = _fingerprints.Fingerprint(body, IsDispatchSite);
                unfollowed.Add(_hasher.Hash(ProgramItemKinds.Unfollowed, name));
            }
            contributions[name] = contribution with
            {
                Fingerprint = Combine(contribution.Fingerprint, flow),
                FlowSites = sitesByCaller.GetValueOrDefault(name, []),
            };
        }
        return program with
        {
            MethodContributions = contributions,
            Items = program.Items.Count == 0 ? program.Items : program.Items.Concat(unfollowed).ToHashSet(),
        };
    }

    // The contribution and the flow fingerprint as one: either changing changes it.
    internal static InputFingerprint Combine(InputFingerprint contribution, InputFingerprint flow)
    {
        Span<byte> bytes = stackalloc byte[32];
        BinaryPrimitives.WriteUInt64LittleEndian(bytes, contribution.First);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes[8..], contribution.Second);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes[16..], flow.First);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes[24..], flow.Second);
        var digest = XxHash128.HashToUInt128(bytes);
        return new((ulong)(digest >> 64), (ulong)digest);
    }
}
