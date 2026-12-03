// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// Leaf types re-ported whole from dotnet/runtime behave as desktop .NET's: Utf8Formatter's date, time span, float and
// decimal forms, FrameworkName's parser, HashCode's combining and its unsupported members, the reflection, interop and
// threading exception types' messages and HRESULTs, StrongNameKeyPair, ParameterModifier, ExceptionHandlingClause,
// UInt128's digit counts, Stopwatch, OperatingSystem's instances and its platform checks that are false on both, and string
// normalization of text that desktop's ICU and NetWasm's invariant mode both leave unchanged.
public sealed class LeafTypesUpstreamCompilationTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void LeafTypesBehaveAsDesktop() =>
        runner.Run(new("LeafTypesUpstream", "LeafTypesUpstream", Source, [0, 1, 7, 255])
        {
            ExposesLegacyTrace = false,
            // DateTimeOffset's local offset reaches the time zone and its WASI reads.
            PlatformWorld = true,
            Matrix = new(CorpusMatrixProfile.Extended),
        });

    private const string Source = """
        using System;
        using System.Buffers;
        using System.Buffers.Text;
        using System.Reflection;
        using System.Runtime.InteropServices;
        using System.Runtime.Versioning;
        using System.Threading;

        namespace LeafTypesUpstream;

        public static class EntryPoint
        {
            private sealed class Clause : ExceptionHandlingClause { }

            private static int Hash(string text)
            {
                var hash = 17;
                foreach (var character in text) hash = hash * 31 + character;
                return hash;
            }

            private static int Hash(ReadOnlySpan<byte> bytes)
            {
                var hash = 19;
                foreach (var value in bytes) hash = hash * 31 + value;
                return hash;
            }

            private static int Mix(int hash, int value) => hash * 31 + value;

            private static int Thrown(Func<object?> action)
            {
                try
                {
                    var value = action();
                    return value is null ? 11 : Hash(value.ToString() ?? "");
                }
                catch (Exception exception)
                {
                    var kind = exception switch
                    {
                        ArgumentNullException => 2,
                        ArgumentOutOfRangeException => 3,
                        ArgumentException => 4,
                        FormatException => 5,
                        PlatformNotSupportedException => 6,
                        NotSupportedException => 7,
                        InvalidOperationException => 8,
                        _ => 9,
                    };
                    return kind * 1000003 + Hash(exception.Message);
                }
            }

            private static int Utf8(int input)
            {
                Span<byte> buffer = stackalloc byte[64];
                var hash = 3;
                var offset = new DateTimeOffset(2017, 1, 3, 8, 8, 5, 768, TimeSpan.FromHours(-(input % 12)));
                foreach (var symbol in new[] { '\0', 'G', 'R', 'l', 'O' })
                {
                    var format = symbol == '\0' ? default : new StandardFormat(symbol);
                    hash = Mix(hash, Utf8Formatter.TryFormat(offset, buffer, out var written, format) ? Hash(buffer[..written]) : -1);
                    hash = Mix(hash, Utf8Formatter.TryFormat(offset.UtcDateTime.AddTicks(input), buffer, out written, format) ? Hash(buffer[..written]) : -1);
                    hash = Mix(hash, Utf8Formatter.TryFormat(offset, buffer[..5], out written, format) ? 1 : written + 7);
                }
                hash = Mix(hash, Thrown(() => Utf8Formatter.TryFormat(offset, new byte[64], out _, new StandardFormat('x'))));
                var span = new TimeSpan(input, 3, 4, 5) + TimeSpan.FromTicks(1234567 * (input + 1));
                foreach (var symbol in new[] { '\0', 'c', 't', 'T', 'g', 'G' })
                {
                    var format = symbol == '\0' ? default : new StandardFormat(symbol);
                    hash = Mix(hash, Utf8Formatter.TryFormat(span, buffer, out var written, format) ? Hash(buffer[..written]) : -1);
                    hash = Mix(hash, Utf8Formatter.TryFormat(-span, buffer, out written, format) ? Hash(buffer[..written]) : -1);
                }
                hash = Mix(hash, Thrown(() => Utf8Formatter.TryFormat(span, new byte[64], out _, new StandardFormat('x'))));
                hash = Mix(hash, Utf8Formatter.TryFormat(input / 3.0, buffer, out var w1, new StandardFormat('E', 3)) ? Hash(buffer[..w1]) : -1);
                hash = Mix(hash, Utf8Formatter.TryFormat((float)input / 7, buffer, out w1) ? Hash(buffer[..w1]) : -1);
                hash = Mix(hash, Utf8Formatter.TryFormat(input / 8m, buffer, out w1, new StandardFormat('F', 2)) ? Hash(buffer[..w1]) : -1);
                hash = Mix(hash, Utf8Formatter.TryFormat(input * 1.5m, buffer, out w1) ? Hash(buffer[..w1]) : -1);
                return hash;
            }

            private static int Framework(int input)
            {
                var hash = 5;
                var name = new FrameworkName(".NETCoreApp,Version=v" + (input % 9) + ".0,Profile=Client");
                hash = Mix(hash, Hash(name.Identifier + "|" + name.Version + "|" + name.Profile + "|" + name.FullName + "|" + name));
                var plain = new FrameworkName("NetWasm", new Version(1, input % 5, 2));
                hash = Mix(hash, Hash(plain.FullName) + (plain == new FrameworkName("NetWasm,Version=1." + (input % 5) + ".2") ? 1 : 0));
                hash = Mix(hash, (name.Equals((object)plain) ? 1 : 0) + (name != plain ? 2 : 0) + (name.Equals(new FrameworkName(name.FullName)) ? 4 : 0));
                hash = Mix(hash, name.GetHashCode() == new FrameworkName(name.FullName).GetHashCode() ? 1 : 0);
                hash = Mix(hash, Thrown(() => new FrameworkName("Only")));
                hash = Mix(hash, Thrown(() => new FrameworkName("A,B,C,D")));
                hash = Mix(hash, Thrown(() => new FrameworkName("Id,Profile=x")));
                hash = Mix(hash, Thrown(() => new FrameworkName("Id,Version=v1.x")));
                hash = Mix(hash, Thrown(() => new FrameworkName("Id, ,Version=v1.0")));
                hash = Mix(hash, Thrown(() => new FrameworkName("")));
                hash = Mix(hash, Thrown(() => new FrameworkName((string)null!)));
                hash = Mix(hash, Thrown(() => new FrameworkName("Id", null!)));
                hash = Mix(hash, Thrown(() => new FrameworkName(" ", new Version(1, 0))));
                return hash;
            }

            private static int Hashing(int input)
            {
                var hash = 7;
                var builder = new HashCode();
                builder.Add(input);
                builder.Add("text");
                builder.Add(input * 2L);
                var combined = HashCode.Combine(input, "text", input * 2L);
                hash = Mix(hash, builder.ToHashCode() == combined ? 1 : 0);
                hash = Mix(hash, HashCode.Combine(input) == HashCode.Combine(input) ? 1 : 0);
                hash = Mix(hash, HashCode.Combine(1, 2, 3, 4, 5, 6, 7, input) == HashCode.Combine(1, 2, 3, 4, 5, 6, 7, input) ? 1 : 0);
                var bytes = new byte[input % 23 + 1];
                for (var i = 0; i < bytes.Length; i++) bytes[i] = (byte)(i * 13 + input);
                var first = new HashCode();
                first.AddBytes(bytes);
                var second = new HashCode();
                second.AddBytes(bytes);
                hash = Mix(hash, first.ToHashCode() == second.ToHashCode() ? 1 : 0);
                var withComparer = new HashCode();
                withComparer.Add("Text", StringComparer.OrdinalIgnoreCase);
                var other = new HashCode();
                other.Add("tEXT", StringComparer.OrdinalIgnoreCase);
                hash = Mix(hash, withComparer.ToHashCode() == other.ToHashCode() ? 1 : 0);
        #pragma warning disable CS0618
                hash = Mix(hash, Thrown(() => builder.GetHashCode()));
                hash = Mix(hash, Thrown(() => builder.Equals((object)builder)));
        #pragma warning restore CS0618
                return hash;
            }

            private static int Exceptions(int input)
            {
                var hash = 11;
                var inner = new InvalidOperationException("inner");
                Exception[] all =
                {
                    new TargetInvocationException(inner), new TargetInvocationException("message", inner),
                    new TargetInvocationException(null, inner), new TargetParameterCountException(),
                    new TargetParameterCountException("count"), new TargetParameterCountException(null, inner),
                    new SemaphoreFullException(), new SemaphoreFullException(null), new SemaphoreFullException("full", inner),
                    new ExternalException(), new ExternalException("external"), new ExternalException(null, inner),
                    new ExternalException("code", input), new COMException(), new COMException(null),
                    new COMException("com", inner), new COMException("code", input),
                };
                foreach (var exception in all)
                {
                    hash = Mix(hash, Hash(exception.Message) + exception.HResult);
                    hash = Mix(hash, exception.InnerException == inner ? 1 : 0);
                    if (exception is ExternalException external) hash = Mix(hash, external.ErrorCode);
                    var text = exception.ToString();
                    hash = Mix(hash, text.Contains("(0x" + exception.HResult.ToString("X8") + ")", StringComparison.Ordinal) ? 1 : 0);
                    hash = Mix(hash, text.Contains(": " + exception.Message, StringComparison.Ordinal) ? 1 : 0);
                    hash = Mix(hash, text.Contains(" ---> ", StringComparison.Ordinal) ? 1 : 0);
                }
                hash = Mix(hash, Thrown(() => new ExternalException("", input).ToString().EndsWith(" (0x" + input.ToString("X8") + ")", StringComparison.Ordinal)));
                hash = Mix(hash, Thrown(() => new ParameterModifier(input % 3)[0]));
                hash = Mix(hash, new ParameterModifier(input % 3 + 1)[0] ? 1 : 0);
        #pragma warning disable SYSLIB0017
                hash = Mix(hash, Thrown(() => new StrongNameKeyPair("container")));
                hash = Mix(hash, Thrown(() => new StrongNameKeyPair(new byte[] { 1 })));
        #pragma warning restore SYSLIB0017
                hash = Mix(hash, Thrown(() => new Clause().FilterOffset));
                hash = Mix(hash, Thrown(() => new Clause().Flags) + Thrown(() => new Clause().TryOffset));
                hash = Mix(hash, Timeout.Infinite + Timeout.InfiniteTimeSpan.Milliseconds);
                return hash;
            }

            private static int Digits(int input)
            {
                var hash = 13;
                var value = (UInt128)(uint)(input + 1);
                for (var i = 0; i < 40; i++)
                {
                    hash = Mix(hash, value.ToString().Length * 100 + value.ToString("X").Length);
                    value = value * 10 + (UInt128)(uint)i;
                }
                hash = Mix(hash, UInt128.MaxValue.ToString().Length + Int128.MinValue.ToString().Length);
                return hash;
            }

            private static int Platform(int input)
            {
                var hash = 17;
                var watch = new System.Diagnostics.Stopwatch();
                hash = Mix(hash, (watch.IsRunning ? 1 : 0) + (watch.ElapsedTicks == 0 ? 2 : 0) + (watch.Elapsed == TimeSpan.Zero ? 4 : 0));
                watch.Start();
                watch.Start();
                hash = Mix(hash, (watch.IsRunning ? 1 : 0) + (watch.ElapsedTicks >= 0 ? 2 : 0) + (watch.ElapsedMilliseconds >= 0 ? 4 : 0));
                watch.Stop();
                var stopped = watch.ElapsedTicks;
                hash = Mix(hash, (watch.IsRunning ? 1 : 0) + (watch.ElapsedTicks == stopped ? 2 : 0));
                watch.Reset();
                hash = Mix(hash, (watch.IsRunning ? 1 : 0) + (watch.ElapsedTicks == 0 ? 2 : 0));
                watch.Restart();
                hash = Mix(hash, watch.IsRunning ? 1 : 0);
                var started = System.Diagnostics.Stopwatch.StartNew();
                hash = Mix(hash, (started.IsRunning ? 1 : 0) + (System.Diagnostics.Stopwatch.IsHighResolution ? 2 : 0));
                hash = Mix(hash, (int)(System.Diagnostics.Stopwatch.Frequency / 1000));
                var stamp = System.Diagnostics.Stopwatch.GetTimestamp();
                hash = Mix(hash, System.Diagnostics.Stopwatch.GetElapsedTime(stamp, stamp) == TimeSpan.Zero ? 1 : 0);
                hash = Mix(hash, System.Diagnostics.Stopwatch.GetElapsedTime(stamp, stamp + System.Diagnostics.Stopwatch.Frequency * (input + 1)).Ticks > 0 ? 1 : 0);
                hash = Mix(hash, System.Diagnostics.Stopwatch.GetElapsedTime(stamp).Ticks >= 0 ? 1 : 0);
                hash = Mix(hash, Hash(new System.Diagnostics.Stopwatch().ToString()));

                foreach (var platform in new[] { PlatformID.Unix, PlatformID.Win32NT, PlatformID.MacOSX, PlatformID.Other, PlatformID.Win32Windows })
                {
                    var system = new OperatingSystem(platform, new Version(4, input % 3, 7, 9));
                    hash = Mix(hash, Hash(system.VersionString + "|" + system + "|" + system.ServicePack + "|" + system.Version));
                    var clone = (OperatingSystem)system.Clone();
                    hash = Mix(hash, (clone.Platform == system.Platform ? 1 : 0) + (clone.Version == system.Version ? 2 : 0) + (ReferenceEquals(clone, system) ? 4 : 0));
                }
                hash = Mix(hash, Thrown(() => new OperatingSystem((PlatformID)(input + 9), new Version(1, 0))));
                hash = Mix(hash, Thrown(() => new OperatingSystem(PlatformID.Unix, null!)));
        #pragma warning disable SYSLIB0051
                hash = Mix(hash, Thrown(() => { new OperatingSystem(PlatformID.Unix, new Version(1, 0)).GetObjectData(null!, default); return null; }));
        #pragma warning restore SYSLIB0051
                hash = Mix(hash, (OperatingSystem.IsWindows() ? 1 : 0) + (OperatingSystem.IsOSPlatform("FreeBSD") ? 2 : 0) + (OperatingSystem.IsWindowsVersionAtLeast(10) ? 4 : 0) + (OperatingSystem.IsAndroid() ? 8 : 0));
                hash = Mix(hash, Thrown(() => OperatingSystem.IsOSPlatform(null!)));
                return hash;
            }

            private static int Normalizing(int input)
            {
                var hash = 19;
                // The corpus runs desktop with ICU and NetWasm runs the invariant mode, so only text both modes leave
                // unchanged is compared: ASCII in every form, and precomposed text in form C.
                var texts = new[] { "plain ascii " + input, "", "Tab\tand\r\nlines " + (input * 7) };
                foreach (var form in new[] { System.Text.NormalizationForm.FormC, System.Text.NormalizationForm.FormD, System.Text.NormalizationForm.FormKC, System.Text.NormalizationForm.FormKD })
                {
                    foreach (var text in texts)
                    {
                        hash = Mix(hash, (text.IsNormalized(form) ? 1 : 0) + (text.AsSpan().IsNormalized(form) ? 2 : 0));
                        hash = Mix(hash, Hash(text.Normalize(form)));
                        hash = Mix(hash, text.AsSpan().GetNormalizedLength(form));
                        var destination = new char[Math.Max(0, text.Length + input % 3 - 1)];
                        hash = Mix(hash, (text.AsSpan().TryNormalize(destination, out var written, form) ? 1 : 0) * 100 + written);
                    }
                }
                var composed = "caf\u00e9 " + input;
                hash = Mix(hash, (composed.IsNormalized() ? 1 : 0) + Hash(composed.Normalize()) + composed.AsSpan().GetNormalizedLength());
                hash = Mix(hash, Thrown(() => "x".Normalize((System.Text.NormalizationForm)(input + 3))));
                hash = Mix(hash, Thrown(() => "x".IsNormalized((System.Text.NormalizationForm)7)));
                hash = Mix(hash, Thrown(() => "x".AsSpan().GetNormalizedLength((System.Text.NormalizationForm)0)));
                return hash;
            }

            public static int Run(int input)
            {
                var hash = Utf8(input);
                hash = Mix(hash, Framework(input));
                hash = Mix(hash, Hashing(input));
                hash = Mix(hash, Exceptions(input));
                hash = Mix(hash, Digits(input));
                hash = Mix(hash, Platform(input));
                hash = Mix(hash, Normalizing(input));
                return hash;
            }
        }
        """;
}
