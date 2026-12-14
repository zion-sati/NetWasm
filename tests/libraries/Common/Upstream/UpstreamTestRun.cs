// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;

namespace Xunit.Upstream;

/// <summary>
/// One generated TUnit test: the rows of an upstream xUnit test method, the skips that apply to it, and the result.
/// Every row runs; the test fails with the rows that failed, and is skipped when nothing ran.
/// </summary>
public sealed class UpstreamTestRun
{
    private const int ReportedFailures = 20;

    private readonly string _id;
    private readonly List<object?[]> _rows = new();
    private readonly List<string> _failures = new();
    private readonly List<string> _skips = new();
    private readonly List<int> _failedRows = new();
    private string? _skipReason;
    private HashSet<int>? _expectedRows;
    private string? _expectedReason;
    private int _expectedFailed;
    private int _row = -1;
    private int _passed;
    private int _failed;

    public UpstreamTestRun(string id) => _id = id;

    /// <summary>Whether upstream's outer-loop tests run (<c>NETWASM_UPSTREAM_OUTERLOOP=1</c>).</summary>
    public static bool OuterLoop => Environment.GetEnvironmentVariable("NETWASM_UPSTREAM_OUTERLOOP") == "1";

    public void Skip(string reason) => _skipReason ??= reason;

    public void SkipWhen(bool condition, string reason)
    {
        if (condition)
        {
            Skip(reason);
        }
    }

    /// <summary>A manifest skip: <paramref name="platform"/> is <c>netwasm</c>, <c>desktop</c> or <c>all</c>.</summary>
    public void SkipOn(string platform, string reason) =>
        SkipWhen(platform == "all" || platform == (UpstreamPlatform.IsNetWasm ? "netwasm" : "desktop"), reason);

    /// <summary>
    /// The manifest's expected failures on <paramref name="platform"/>: the listed rows, or every row when none are
    /// listed. They count as skipped while they fail, and fail the test once they pass.
    /// </summary>
    public void ExpectFailures(string platform, int[] rows, string reason)
    {
        if (platform == "all" || platform == (UpstreamPlatform.IsNetWasm ? "netwasm" : "desktop"))
        {
            _expectedRows = new HashSet<int>(rows);
            _expectedReason = reason;
        }
    }

    public void Add(object?[] row, string? skip = null)
    {
        if (skip is null)
        {
            _rows.Add(row);
        }
        else
        {
            _skips.Add($"row {_rows.Count + _skips.Count}: {skip}");
        }
    }

    public void AddRows(string member, Func<IEnumerable> source)
    {
        if (_skipReason is not null)
        {
            return;
        }

        try
        {
            foreach (object? row in source())
            {
                _rows.Add(row as object?[] ?? new[] { row });
            }
        }
        catch (Exception exception)
        {
            _failed++;
            _failures.Add($"{member} (data): {Describe(exception)}");
        }
    }

    public IEnumerable<object?[]> Rows()
    {
        if (_skipReason is not null)
        {
            yield break;
        }

        for (int i = 0; i < _rows.Count; i++)
        {
            _row = i;
            yield return _rows[i];
        }
    }

    public void Passed()
    {
        if (IsExpectedFailure(_row))
        {
            _failed++;
            _failedRows.Add(_row);
            _failures.Add($"row {_row} ({Show(_rows[_row])}) passes, but upstream.json expects it to fail ({_expectedReason}); remove it there.");
            return;
        }

        _passed++;
    }

    public void Failed(Exception exception)
    {
        // A test-utility stub that skips (RemoteExecutor, DebuggerAttributes) skips the row, also when it ran inside
        // Assert.Throws, which reports it as the wrong exception with the stub's exception inside.
        if (SkipOf(exception) is { } skip)
        {
            _skips.Add($"row {_row}: {skip.Message}");
            return;
        }

        if (IsExpectedFailure(_row))
        {
            _expectedFailed++;
            return;
        }

        _failedRows.Add(_row);
        _failed++;
        if (_failures.Count < ReportedFailures)
        {
            _failures.Add($"row {_row} ({Show(_rows[_row])}): {Describe(exception)}");
        }
    }

    public Task CompleteAsync()
    {
        if (_failed > 0)
        {
            var message = new StringBuilder($"{_id}: {_failed} of {_rows.Count} rows failed (rows {string.Join(", ", _failedRows)}).");
            foreach (string failure in _failures)
            {
                message.Append('\n').Append(failure);
            }

            throw new UpstreamTestFailure(message.ToString());
        }

        if (_skipReason is not null)
        {
            global::TUnit.Core.Skip.Test(_skipReason);
        }

        if (_passed == 0 && _expectedFailed > 0)
        {
            global::TUnit.Core.Skip.Test($"expected to fail: {_expectedReason}");
        }

        if (_passed == 0 && _skips.Count > 0)
        {
            global::TUnit.Core.Skip.Test(string.Join("; ", _skips));
        }

        return Task.CompletedTask;
    }

    public T Arg<T>(object?[] row, int position) => Convert<T>(row[position]);

    public T Arg<T>(object?[] row, int position, T fallback) => row.Length > position ? Convert<T>(row[position]) : fallback;

    public T[] Params<T>(object?[] row, int position)
    {
        if (row.Length == position + 1 && row[position] is T[] array)
        {
            return array;
        }

        var values = new T[Math.Max(0, row.Length - position)];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = Convert<T>(row[position + i]);
        }

        return values;
    }

    private bool IsExpectedFailure(int row) => _expectedRows is not null && (_expectedRows.Count == 0 || _expectedRows.Contains(row));

    /// <summary>The conversions xUnit makes from a row value to a parameter: numeric widening and enums.</summary>
    private static T Convert<T>(object? value)
    {
        if (value is T typed)
        {
            return typed;
        }

        if (value is null)
        {
            return default!;
        }

        Type target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        if (target.IsEnum)
        {
            return (T)Enum.ToObject(target, value);
        }

        return (T)System.Convert.ChangeType(value, target, CultureInfo.InvariantCulture);
    }

    private static string Show(object?[] row)
    {
        var text = new StringBuilder();
        for (int i = 0; i < row.Length; i++)
        {
            text.Append(i == 0 ? "" : ", ").Append(row[i] switch
            {
                null => "null",
                string s => "\"" + Clip(s, 60) + "\"",
                var other => Clip(other.ToString() ?? "", 60),
            });
        }

        return Clip(text.ToString(), 200);
    }

    private static Microsoft.DotNet.XUnitExtensions.SkipTestException? SkipOf(Exception exception) => exception switch
    {
        Microsoft.DotNet.XUnitExtensions.SkipTestException skip => skip,
        Xunit.Sdk.XunitException { InnerException: Microsoft.DotNet.XUnitExtensions.SkipTestException skip } => skip,
        _ => null,
    };

    private static string Describe(Exception exception)
    {
        string text = $"{exception.GetType().FullName}: {exception.Message}";
        if (exception.InnerException is { } inner)
        {
            text += $" --> {inner.GetType().FullName}: {inner.Message}";
        }

        return Clip(text.Replace("\r", "\\r").Replace("\n", "\\n"), 400);
    }

    private static string Clip(string text, int length) => text.Length > length ? text.Substring(0, length) + "..." : text;
}

/// <summary>The failure of a generated test, with the rows that failed.</summary>
public sealed class UpstreamTestFailure : Exception
{
    public UpstreamTestFailure(string message) : base(message)
    {
    }
}

/// <summary>Which of upstream's platform, runtime and configuration filters the running lane matches.</summary>
public static class UpstreamPlatform
{
#if NETWASM
    public static bool IsNetWasm => true;
#else
    public static bool IsNetWasm => false;
#endif

    /// <summary>The desktop lane runs on CoreCLR; NetWasm is neither CoreCLR nor Mono.</summary>
    public static bool IsCoreClr => !IsNetWasm;

    public static bool Matches(TestPlatforms platforms) => (platforms & Current) != 0;

    public static bool Matches(TestRuntimes runtimes) => IsCoreClr && (runtimes & TestRuntimes.CoreCLR) != 0;

    public static bool Matches(TargetFrameworkMonikers frameworks) => (frameworks & TargetFrameworkMonikers.Netcoreapp) != 0;

    /// <summary>The lanes build their tests in Release.</summary>
    public static bool Matches(RuntimeConfiguration configurations) => (configurations & RuntimeConfiguration.Release) != 0;

    /// <summary>The lanes run without JIT stress modes.</summary>
    public static bool Matches(RuntimeTestModes modes) => modes == RuntimeTestModes.Any || (modes & RuntimeTestModes.RegularRun) != 0;

    private static TestPlatforms Current =>
        IsNetWasm ? TestPlatforms.Wasi
        : OperatingSystem.IsWindows() ? TestPlatforms.Windows
        : OperatingSystem.IsLinux() ? TestPlatforms.Linux
        : OperatingSystem.IsMacOS() ? TestPlatforms.OSX
        : OperatingSystem.IsFreeBSD() ? TestPlatforms.FreeBSD
        : 0;
}
