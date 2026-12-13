// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#nullable enable

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

// What the copied Regex tests use from upstream files that the suite does not copy.

namespace System.Text.RegularExpressions.Tests
{
    /// <summary>
    /// Upstream's RegexGeneratorHelper.netcoreapp.cs runs the Regex source generator through Roslyn at run time. Neither
    /// lane carries Roslyn, and RegexHelpers lists the source-generated engine only when
    /// PlatformDetection.IsReflectionEmitSupported is true, which it is not here; the generator's output is tested at
    /// build time instead (GeneratedRegex declarations compile through NetWasm.App.Ref's generator).
    /// </summary>
    public static class RegexGeneratorHelper
    {
        public static Task<Regex> SourceGenRegexAsync(string pattern, CultureInfo? culture, RegexOptions? options = null, TimeSpan? matchTimeout = null) =>
            throw new NotSupportedException("The Regex source generator does not run at run time in these lanes.");

        public static Task<Regex[]> SourceGenRegexAsync((string pattern, CultureInfo? culture, RegexOptions? options, TimeSpan? matchTimeout)[] regexes) =>
            throw new NotSupportedException("The Regex source generator does not run at run time in these lanes.");
    }
}

namespace GB18030.Tests
{
    /// <summary>
    /// The members of upstream's ComplianceTests/GB18030/TestHelper.cs that the Regex tests use, with its code-point
    /// ranges and cultures. Upstream's file reads its test strings from embedded resources this suite does not carry.
    /// </summary>
    public static class TestHelper
    {
        internal static IEnumerable<int> CjkNewCodePoints { get; } = Enumerable.Range(0x9FF0, 0x9FFF - 0x9FF0 + 1);

        internal static IEnumerable<int> CjkExtensionANewCodePoints { get; } = Enumerable.Range(0x4DB6, 0x4DBF - 0x4DB6 + 1);

        internal static CultureInfo[] Cultures { get; } =
        [
            CultureInfo.CurrentCulture,
            CultureInfo.InvariantCulture,
            UpstreamCulture.Get("zh-CN"),
        ];
    }
}
