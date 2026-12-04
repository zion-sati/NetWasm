// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// The small types re-ported whole from dotnet/runtime behave as desktop .NET's: CharEnumerator (clone, reset and what
// a disposed enumerator does), SpanLineEnumerator, NumberStyles, FormattableStringFactory, EditorBrowsableAttribute,
// EventSourceException's messages, the generic collection extensions, CollectionsMarshal, and Progress<T> reporting
// through the synchronization context it captured. Parsing with an invalid NumberStyles throws desktop's message.
public sealed class SmallTypesUpstreamCompilationTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void SmallTypesBehaveAsDesktop() =>
        runner.Run(new("SmallTypesUpstream", "SmallTypesUpstream", Source, [0, 1, 7])
        {
            ExposesLegacyTrace = false,
            Matrix = new(CorpusMatrixProfile.Extended),
        });

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Collections.ObjectModel;
        using System.ComponentModel;
        using System.Diagnostics.Tracing;
        using System.Globalization;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;
        using System.Threading;

        namespace SmallTypesUpstream;

        public static class EntryPoint
        {
            private static int Hash(string text)
            {
                var hash = 17;
                foreach (var character in text) hash = hash * 31 + character;
                return hash;
            }

            private static int Mix(int hash, int value) => hash * 31 + value;

            private static int Thrown(Action action)
            {
                try
                {
                    action();
                    return 1;
                }
                catch (Exception exception)
                {
                    // Type names are not compiled in by default, so the exception's type is told by its kind.
                    var kind = exception switch
                    {
                        ArgumentNullException => 2,
                        ArgumentOutOfRangeException => 3,
                        ArgumentException => 4,
                        ObjectDisposedException => 5,
                        InvalidOperationException => 6,
                        NullReferenceException => 7,
                        _ => 9,
                    };
                    return kind * 1000003 + Hash(exception.Message);
                }
            }

            private static int CharEnumeration(string text)
            {
                var hash = 0;
                var enumerator = text.GetEnumerator();
                hash = Mix(hash, Thrown(() => _ = enumerator.Current));
                while (enumerator.MoveNext()) hash = Mix(hash, enumerator.Current);
                hash = Mix(hash, Thrown(() => _ = enumerator.Current));
                enumerator.Reset();
                enumerator.MoveNext();
                var clone = (CharEnumerator)enumerator.Clone();
                enumerator.MoveNext();
                hash = Mix(hash, clone.Current);
                hash = Mix(hash, enumerator.Current);
                enumerator.Dispose();
                hash = Mix(hash, Thrown(() => enumerator.MoveNext()));
                hash = Mix(hash, Thrown(() => _ = enumerator.Current));
                hash = Mix(hash, clone.MoveNext() ? clone.Current : -1);
                return hash;
            }

            private static int Lines(string text)
            {
                var hash = 0;
                foreach (var line in text.AsSpan().EnumerateLines()) hash = Mix(Mix(hash, line.Length), Hash(line.ToString()));
                return hash;
            }

            private static int Styles(int input)
            {
                var hash = (int)NumberStyles.Any;
                hash = Mix(hash, (int)NumberStyles.Currency);
                hash = Mix(hash, (int)NumberStyles.HexNumber + (int)NumberStyles.BinaryNumber);
                hash = Mix(hash, int.Parse("(1,234)", NumberStyles.AllowParentheses | NumberStyles.AllowThousands, CultureInfo.InvariantCulture));
                hash = Mix(hash, int.Parse("  7f  ", NumberStyles.HexNumber, CultureInfo.InvariantCulture) + input);
                hash = Mix(hash, Thrown(() => int.Parse("1", (NumberStyles)0x10000, CultureInfo.InvariantCulture)));
                hash = Mix(hash, Thrown(() => int.Parse("1", NumberStyles.AllowHexSpecifier | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture)));
                hash = Mix(hash, Thrown(() => decimal.Parse("1", NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture)));
                hash = Mix(hash, Thrown(() => decimal.Parse("1", (NumberStyles)0x10000, CultureInfo.InvariantCulture)));
                hash = Mix(hash, Thrown(() => double.Parse("1", NumberStyles.AllowBinarySpecifier, CultureInfo.InvariantCulture)));
                return hash;
            }

            private static int Formattable(int input)
            {
                var formattable = FormattableStringFactory.Create("{0}-{1}:{2}", input, "x", 2.5);
                var hash = Hash(formattable.ToString(CultureInfo.InvariantCulture));
                hash = Mix(hash, Hash(formattable.Format) + formattable.ArgumentCount);
                hash = Mix(hash, Hash(formattable.GetArgument(1)!.ToString()!) + formattable.GetArguments().Length);
                hash = Mix(hash, Hash(FormattableString.Invariant(formattable)));
                hash = Mix(hash, Thrown(() => FormattableStringFactory.Create(null!, 1)));
                hash = Mix(hash, Thrown(() => FormattableStringFactory.Create("{0}", null!)));
                return hash;
            }

            private static int Attributes()
            {
                var never = new EditorBrowsableAttribute(EditorBrowsableState.Never);
                var other = new EditorBrowsableAttribute(EditorBrowsableState.Never);
                var always = new EditorBrowsableAttribute();
                var hash = (int)never.State * 7 + (int)always.State;
                hash = Mix(hash, (never.Equals(other) ? 1 : 0) + (never.Equals(always) ? 2 : 0) + (never.Equals(null) ? 4 : 0));
                return hash;
            }

            private static int EventSourceExceptions()
            {
                var hash = Hash(new EventSourceException().Message);
                hash = Mix(hash, Hash(new EventSourceException(null).Message));
                hash = Mix(hash, Hash(new EventSourceException("custom").Message));
                var inner = new InvalidOperationException("inner");
                var outer = new EventSourceException(null, inner);
                hash = Mix(hash, Hash(outer.Message) + (outer.InnerException == inner ? 1 : 0));
                return hash;
            }

            private static int Extensions(int input)
            {
                var dictionary = new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 };
                IReadOnlyDictionary<string, int> readOnly = dictionary;
                var hash = readOnly.GetValueOrDefault("a") + readOnly.GetValueOrDefault("z") + readOnly.GetValueOrDefault("z", input);
                hash = Mix(hash, (dictionary.TryAdd("c", 3) ? 1 : 0) + (dictionary.TryAdd("a", 9) ? 2 : 0));
                hash = Mix(hash, (dictionary.Remove("b", out var removed) ? removed : -1) + (dictionary.Remove("z", out var missing) ? 100 : missing));
                var list = new List<int> { 1, 2, 3 };
                ReadOnlyCollection<int> readOnlyList = list.AsReadOnly();
                ReadOnlyDictionary<string, int> readOnlyDictionary = dictionary.AsReadOnly();
                hash = Mix(hash, readOnlyList.Count * 10 + readOnlyDictionary.Count);
                list.AddRange([4, 5]);
                list.InsertRange(1, [input, input + 1]);
                Span<int> destination = stackalloc int[list.Count];
                list.CopyTo(destination);
                foreach (var value in destination) hash = Mix(hash, value);
                hash = Mix(hash, Thrown(() => list.InsertRange(99, [1])));
                hash = Mix(hash, Thrown(() => list.CopyTo(new int[2].AsSpan())));
                return hash;
            }

            private static int Marshalled(int input)
            {
                var list = new List<int> { 1, 2, 3 };
                var span = CollectionsMarshal.AsSpan(list);
                span[0] = input;
                var hash = list[0] + span.Length;
                CollectionsMarshal.SetCount(list, 5);
                hash = Mix(hash, list.Count + list[4]);
                CollectionsMarshal.SetCount(list, 1);
                hash = Mix(hash, list.Count + list[0]);
                hash = Mix(hash, Thrown(() => CollectionsMarshal.SetCount(list, -1)));
                hash = Mix(hash, CollectionsMarshal.AsSpan((List<int>?)null).Length);
                var dictionary = new Dictionary<string, int> { ["a"] = 1 };
                ref var a = ref CollectionsMarshal.GetValueRefOrNullRef(dictionary, "a");
                a += 10;
                hash = Mix(hash, dictionary["a"] + (Unsafe.IsNullRef(ref CollectionsMarshal.GetValueRefOrNullRef(dictionary, "z")) ? 1 : 0));
                ref var added = ref CollectionsMarshal.GetValueRefOrAddDefault(dictionary, "n", out var existed);
                added = input + 5;
                hash = Mix(hash, dictionary["n"] + (existed ? 100 : 0));
                CollectionsMarshal.GetValueRefOrAddDefault(dictionary, "n", out existed);
                hash = Mix(hash, existed ? 1 : 0);
                return hash;
            }

            private sealed class QueueContext : SynchronizationContext
            {
                public readonly Queue<(SendOrPostCallback Callback, object? State)> Posted = new();
                public override void Post(SendOrPostCallback callback, object? state) => Posted.Enqueue((callback, state));
                public void Drain()
                {
                    while (Posted.TryDequeue(out var work)) work.Callback(work.State);
                }
            }

            private static int Reporting(int input)
            {
                var previous = SynchronizationContext.Current;
                var context = new QueueContext();
                SynchronizationContext.SetSynchronizationContext(context);
                try
                {
                    var sum = 0;
                    var events = 0;
                    var progress = new Progress<int>(value => sum += value);
                    progress.ProgressChanged += (sender, value) => events += value * 10 + (sender == progress ? 1 : 0);
                    IProgress<int> reporter = progress;
                    reporter.Report(input);
                    reporter.Report(3);
                    var hash = sum * 100 + context.Posted.Count;
                    context.Drain();
                    hash = Mix(hash, sum);
                    hash = Mix(hash, events);
                    var silent = new Progress<int>();
                    ((IProgress<int>)silent).Report(1);
                    hash = Mix(hash, context.Posted.Count);
                    hash = Mix(hash, Thrown(() => new Progress<int>(null!)));
                    return hash;
                }
                finally
                {
                    SynchronizationContext.SetSynchronizationContext(previous);
                }
            }

            public static int Run(int input)
            {
                var hash = CharEnumeration("ab" + input);
                hash = Mix(hash, Lines("one\r\ntwo\nthree\rfour\u2028five\f\u0085six\n" + input));
                hash = Mix(hash, Lines(""));
                hash = Mix(hash, Lines("\n"));
                hash = Mix(hash, Styles(input));
                hash = Mix(hash, Formattable(input));
                hash = Mix(hash, Attributes());
                hash = Mix(hash, EventSourceExceptions());
                hash = Mix(hash, Extensions(input));
                hash = Mix(hash, Marshalled(input));
                hash = Mix(hash, Reporting(input));
                return hash;
            }
        }
        """;
}
