// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// Nullable<T> and the Nullable helpers behave as desktop .NET's: Value on an empty nullable throws with desktop's
// message, and equality, comparison, hashing, text and GetValueOrDefault answer alike. Nullable.GetUnderlyingType throws
// PlatformNotSupportedException, as runtime generic type metadata is outside the profile, so the fixture leaves it out.
public sealed class NullableUpstreamCompilationTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void NullableBehavesAsDesktop() =>
        runner.Run(new("NullableUpstream", "NullableUpstream", Source, [0, 1, 7])
        {
            ExposesLegacyTrace = false,
            Matrix = new(CorpusMatrixProfile.Extended),
        });

    private const string Source = """
        using System;

        namespace NullableUpstream;

        public static class EntryPoint
        {
            private static int Hash(string text)
            {
                var hash = 17;
                foreach (var character in text) hash = hash * 31 + character;
                return hash;
            }

            public static int Run(int input)
            {
                int? empty = input > 1000 ? input : null;
                int? some = input;
                var hash = 0;
                try
                {
                    hash = empty!.Value;
                }
                catch (InvalidOperationException exception)
                {
                    hash = Hash(exception.Message);
                }
                hash = hash * 31 + (empty.HasValue ? 1 : 0) + (some.HasValue ? 2 : 0);
                hash = hash * 31 + empty.GetValueOrDefault() + empty.GetValueOrDefault(5) + some.GetValueOrDefault(9);
                hash = hash * 31 + (empty.Equals(null) ? 1 : 0) + (some.Equals(input) ? 2 : 0) + (some.Equals("x") ? 4 : 0);
                hash = hash * 31 + empty.GetHashCode() + some.GetHashCode();
                hash = hash * 31 + Hash(empty.ToString() + "|" + some.ToString());
                hash = hash * 31 + Nullable.Compare(empty, some) + 3 * Nullable.Compare(some, empty) + 9 * Nullable.Compare(some, some);
                hash = hash * 31 + (Nullable.Equals(empty, null) ? 1 : 0) + (Nullable.Equals(some, (int?)input) ? 2 : 0);
                hash = hash * 31 + Nullable.GetValueRefOrDefaultRef(in some);
                return hash;
            }
        }
        """;
}
