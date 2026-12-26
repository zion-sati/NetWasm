// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// The order of what a caller can pass, on sets that hold at most one fact about objects that are not null: an object of an
// exact class says more than one of several classes, or of a class not known, and any other value says only itself.
internal static class ArgumentFacts
{
    // Adds what one more caller passes; false where the set already says as much.
    public static bool Join(HashSet<ScalarConstant> values, ScalarConstant value)
    {
        if (values.Contains(value)) return false;
        if (value is not ScalarConstant.NonNull passed ||
            values.OfType<ScalarConstant.NonNull>().SingleOrDefault() is not { } held)
        {
            return values.Add(value);
        }
        var joined = held is ScalarConstant.ObjectOfSeveralTypes || passed is ScalarConstant.ObjectOfSeveralTypes ||
            held is ScalarConstant.ExactObject && passed is ScalarConstant.ExactObject
                ? new ScalarConstant.ObjectOfSeveralTypes()
                : new ScalarConstant.NonNull();
        if (joined == held) return false;
        values.Remove(held);
        return values.Add(joined);
    }

    // Whether what `general` says holds of every value `specific` says.
    public static bool Covers(ScalarConstant general, ScalarConstant specific) =>
        general == specific || general is ScalarConstant.NonNull and not ScalarConstant.ExactObject && specific is ScalarConstant.NonNull;

    // Whether the value is one of those seen: an object of a class no longer known is, only less is known of it.
    public static bool WasSeen(HashSet<ScalarConstant> seen, ScalarConstant value) =>
        seen.Any(one => Covers(one, value) || Covers(value, one) && value is not ScalarConstant.ObjectOfSeveralTypes);

    // The set without the classes its objects have.
    public static HashSet<ScalarConstant> WithoutTypes(HashSet<ScalarConstant> values) =>
        [.. values.Select(static value => value is ScalarConstant.NonNull ? new ScalarConstant.NonNull() : value)];
}
