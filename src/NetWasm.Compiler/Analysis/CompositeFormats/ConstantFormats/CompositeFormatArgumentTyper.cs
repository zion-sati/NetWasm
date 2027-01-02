// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;

internal sealed class CompositeFormatArgumentTyper(
    IToStringOnlyTypeClassifier toStringOnly,
    INullableTypeResolver nullables,
    ITypeFinder types) : ICompositeFormatArgumentTyper
{
    private const string FormattedHole = "System.Text.FormattedHole`1";
    private const string ItemFormattedHole = "System.Text.ItemFormattedHole`1";
    private const string ToStringHole = "System.Text.ToStringHole`1";
    private const string HexHole = "System.Text.HexHole`1";
    private const string UnnamedHole = "System.Text.UnnamedHole`1";

    private readonly IToStringOnlyTypeClassifier _toStringOnly =
        toStringOnly ?? throw new ArgumentNullException(nameof(toStringOnly));
    private readonly INullableTypeResolver _nullables =
        nullables ?? throw new ArgumentNullException(nameof(nullables));
    private readonly ITypeFinder _types =
        types ?? throw new ArgumentNullException(nameof(types));

    public CompositeFormatArguments Type(
        CompositeFormatScan scan,
        CompositeFormatSources sources,
        ConstantFormat format,
        Lazy<IReadOnlyDictionary<int, ImmutableArray<CliTypeIdentity?>>> declared)
    {
        var count = sources.Arguments.Length;
        var arguments = new CliTypeIdentity[count];
        var holes = new CliTypeIdentity[count];
        var boxOf = new int?[count];
        for (var argument = 0; argument < count; argument++)
        {
            var (offset, slot, reader) = sources.Arguments[argument];
            var bit = 1u << argument;
            var formatted = (format.ItemFormatted & bit) == 0 ? FormattedHole : ItemFormattedHole;
            if (scan.Origins.Producer(offset, slot) is { } box &&
                Unboxed(scan.Body.Instructions[box]) is { } value &&
                scan.Origins.IsOnlyReadBy(box, reader))
            {
                arguments[argument] = value;
                holes[argument] = Hole(
                    (format.ItemFormatted & bit) != 0 && (format.OtherThanHex & bit) == 0 &&
                    CompositeFormatValues.PrimitiveIntegers.Contains(value.CanonicalName)
                        ? HexHole
                        : formatted,
                    value);
                boxOf[argument] = box;
                continue;
            }
            // A null literal is a string's null to the hole, which writes nothing for it. The element's store is
            // reached, so the static types hold its entry stack, as deep as the validated one.
            var reference = scan.Origins.Producer(offset, slot) is { } literal &&
                scan.Body.Instructions[literal].Operation == CilOperation.LoadNull
                ? CompositeFormatValues.String
                : declared.Value[offset][slot];
            if (reference is { IsValueType: false } && _toStringOnly.IsToStringOnly(reference))
            {
                arguments[argument] = reference;
                holes[argument] = Hole(ToStringHole, reference);
            }
            else
            {
                arguments[argument] = CompositeFormatValues.Object;
                holes[argument] = Hole(formatted, CompositeFormatValues.Object);
            }
        }
        // An argument no hole names is never formatted, as string.Format never formats it (a resource key's format
        // under System.Resources.UseSystemResourceKeys names none), so its hole type carries no formatting.
        var occurrences = CompositeFormatParser.HoleOccurrences(format.Encoded);
        for (var argument = 0; argument < count; argument++)
        {
            if (occurrences[argument] == 0)
            {
                holes[argument] = Hole(UnnamedHole, arguments[argument]);
            }
        }
        return new([.. arguments], [.. holes], [.. boxOf]);
    }

    // The value a box of a closed value type other than Nullable<T> boxes, which its hole takes as it is. A boxed
    // Nullable<T> is its value or null, as an object hole formats it.
    private CliTypeIdentity? Unboxed(CilInstruction instruction) =>
        instruction is { Operation: CilOperation.Box, Operand: CilOperand.TypeIdentity { Value: var type } } &&
        type.IsValueType && !type.ContainsGenericParameters && _nullables.Resolve(type) is null
            ? type
            : null;

    private CliTypeIdentity Hole(string hole, CliTypeIdentity type) =>
        CliTypeIdentity.GenericInstantiation(CliTypeIdentity.FromDefinition(_types.FindType(hole, "a formatted string")), [type]);
}
