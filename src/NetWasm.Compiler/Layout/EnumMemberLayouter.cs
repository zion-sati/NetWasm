// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

/// <summary>Lays out an enum's members in the order desktop .NET lists them, each with the static storage of its name.</summary>
internal sealed class EnumMemberLayouter(ManagedStaticDataBuildState state) : IEnumMemberLayouter
{
    private readonly ManagedStaticDataBuildState _state = state ?? throw new ArgumentNullException(nameof(state));

    public ImmutableArray<EnumMetadataMemberLayout> Layout(PendingEnumMetadata pending)
    {
        ArgumentNullException.ThrowIfNull(pending);
        return pending.Members.Select(member =>
        {
            var nameLayout = new StringLayout(0, 0, 0);
            if ((pending.Payload & EnumMetadataPayload.Names) != 0 &&
                !_state.Strings.TryGetValue(member.Name, out nameLayout))
            {
                throw new CompilerException(new CompilerDiagnostic(
                    DiagnosticCode.RuntimeContract,
                    $"enum member name '{member.Name}' was not assigned static storage"));
            }
            return new EnumMetadataMemberLayout(
                member.Name,
                member.RawValue,
                nameLayout);
        })
        // EnumInfo<TStorage> stores signed integer enums in their unsigned
        // storage representation. RawValue already contains the
        // width-normalized bits, so this is the desktop ordering for both
        // signed and unsigned underlying types. LINQ's stable ordering
        // keeps declaration order for aliases with equal values.
        .OrderBy(member => member.RawValue)
        .ToImmutableArray();
    }
}
