// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;

internal sealed class CompositeFormatTextSelector : ICompositeFormatTextSelector
{
    // The most arguments a message other than one of keys passes to StringCompositeFormat.
    private const int MaximumStringArguments = 3;

    // AppendFormat writes each hole to the builder as it goes, which only CompositeFormatBuilder does.
    public CliTypeIdentity[]? Select(
        CompositeFormatCall call, ConstantFormat format, CompositeFormatArguments arguments) =>
        call.Builder ? null
        : call.Keys ? KeyArguments(arguments.Types, arguments.BoxOf)
        : StringArguments(
            call, arguments.Types.Length, format.ItemFormatted, format.Encoded, arguments.Types, arguments.BoxOf);

    // The type each argument of a call of keys has for StringCompositeFormat.Format: a boxed integer's is string, as Text
    // writes it; any other box stays and is an object's; a reference keeps its own. The call takes no provider, its key
    // format no item format or alignment, and it passes no more arguments than Format takes, as CompositeFormatCallResolver
    // finds only such calls of keys and a params array the call builds has no more elements than that.
    private static CliTypeIdentity[] KeyArguments(
        ImmutableArray<CliTypeIdentity> arguments, ImmutableArray<int?> boxOf) =>
    [
        .. arguments.Select((type, argument) => boxOf[argument] is null ? type
            : CompositeFormatValues.PrimitiveIntegers.Contains(type.CanonicalName) ? CompositeFormatValues.String
            : CompositeFormatValues.Object),
    ];

    // The type each argument has for StringCompositeFormat.Format, a boxed integer's being string as Text writes it;
    // null where the call keeps TypedCompositeFormat: a provider, an item format, an alignment, more arguments than it
    // takes, or an argument of another kind, or a class (other than string) named by more than one hole.
    private static CliTypeIdentity[]? StringArguments(
        CompositeFormatCall call, int count, uint itemFormatted, string encoded, ImmutableArray<CliTypeIdentity> arguments, ImmutableArray<int?> boxOf)
    {
        if (call.Provider || itemFormatted != 0 || count > MaximumStringArguments || CompositeFormatParser.HasAlignment(encoded))
        {
            return null;
        }
        var occurrences = CompositeFormatParser.HoleOccurrences(encoded);
        var types = new CliTypeIdentity[count];
        for (var argument = 0; argument < count; argument++)
        {
            var type = arguments[argument];
            if (boxOf[argument] is not null)
            {
                if (!CompositeFormatValues.PrimitiveIntegers.Contains(type.CanonicalName))
                {
                    return null;
                }
                types[argument] = CompositeFormatValues.String;
            }
            else if (!type.IsValueType && !ReferenceEquals(type, CompositeFormatValues.Object) &&
                (type.CanonicalName == CompositeFormatValues.String.CanonicalName || occurrences[argument] <= 1))
            {
                types[argument] = type;
            }
            else
            {
                return null;
            }
        }
        return types;
    }
}
