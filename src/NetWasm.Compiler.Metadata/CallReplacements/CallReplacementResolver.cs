// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.CallReplacements;

internal sealed class CallReplacementResolver(
    ICallReplacementMethodFinder definitions,
    IReplacedCallReader calls,
    ICallReplacementTargetValidator targets,
    ICallReplacementSignatureValidator signatures,
    IMethodInstanceResolver methods) : ICallReplacementResolver
{
    private readonly ICallReplacementMethodFinder _definitions = definitions ??
        throw new ArgumentNullException(nameof(definitions));
    private readonly IReplacedCallReader _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly ICallReplacementTargetValidator _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly ICallReplacementSignatureValidator _signatures = signatures ??
        throw new ArgumentNullException(nameof(signatures));
    private readonly IMethodInstanceResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public ImmutableDictionary<CallReplacementSite, EntityKey> Resolve(ImmutableArray<CallReplacement> replacements)
    {
        var resolved = ImmutableDictionary.CreateBuilder<CallReplacementSite, EntityKey>();
        foreach (var replacement in replacements)
        {
            var (caller, offset, target) = replacement;
            var call = _calls.Read(_definitions.Find(caller), offset) ?? throw InvalidCallReplacementException.Create(
                caller, offset, "no call or newobj instruction starts there");
            _targets.Validate(target, _definitions.Find(target));
            _signatures.Validate(replacement, Instance(caller, call.MethodToken, offset), call.Constructs,
                Instance(target, target.MetadataToken, 0));
            if (!resolved.TryAdd(new(Key(caller), offset), Key(target)))
                throw InvalidCallReplacementException.Create(caller, offset, "the list replaces it twice");
        }
        return resolved.ToImmutable();
    }

    // The method a token of the named method's assembly names, resolved as the method's own body would resolve it.
    private MethodInstanceModel Instance(CallReplacementMethod method, int token, int offset) =>
        _methods.ResolveMethodInstance(new(method.Assembly), token, Key(method).ToString(), offset);

    private static EntityKey Key(CallReplacementMethod method) => new(new(method.Assembly), method.MetadataToken);
}
