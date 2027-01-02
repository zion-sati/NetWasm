// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text.Unicode;

namespace NetWasm.Compiler.Tests.BarebonesPrograms;

// Programs that use what a library needs to read and write documents, whose results are the same in C# on .NET and in barebones C#.
// Desktop .NET runs this file as part of the tests, and BarebonesDocumentCompilationTests compiles it as a barebones program.
internal static class BarebonesDocuments
{
    public const int Count = 9;

    // Whole and cut characters of each length, and what stands for none: too long, half of a pair, past the last one, no beginning.
    private static ReadOnlySpan<byte> Bytes =>
    [
        0x41, 0xC3, 0xBC, 0xE5, 0xA4, 0x9A, 0xF0, 0x9F, 0x98, 0x80, 0x42, 0x80, 0xC1, 0x81, 0xC2, 0x43, 0xE0, 0x9F, 0xBF, 0xE0, 0xA0, 0x80,
        0xED, 0x9F, 0xBF, 0xED, 0xA0, 0x80, 0xEE, 0x80, 0x44, 0xF0, 0x8F, 0xBF, 0xBF, 0xF0, 0x90, 0x80, 0xF4, 0x8F, 0xBF, 0xBF, 0xF4, 0x90,
        0x80, 0x80, 0xF5, 0xF1, 0x80, 0x80, 0x45, 0xEF, 0xBF, 0xBF, 0xFF, 0xF3,
    ];

    private static ReadOnlySpan<char> Characters =>
    [
        'a', '\u007F', '\u0080', '\u07FF', '\u0800', '\uD7FF', '\uD800', '\uDC00', 'b', '\uDBFF', '\uDFFF', '\uD83D', 'c', '\uDE00',
        '\uD83D', '\uD83D', '\uDE00', '\uE000', '\uFFFF', '\uDC00', 'd', '\uD800',
    ];

    // The low 4 bits choose the program, and the 8 above them are its value.
    public static int Run(int input)
    {
        int value = input >> 4 & 255;
        return (input & 15) switch
        {
            0 => ToUtf16(value),
            1 => FromUtf16(value),
            2 => RoundTrip(value),
            3 => Surrogates(value),
            4 => Unaligned(value),
            5 => Buffered(value),
            6 => Written(value),
            7 => Read(value),
            8 => Refused(value),
            _ => 0,
        };
    }

    // Every part of the bytes into every smaller destination.
    private static int ToUtf16(int value)
    {
        var source = Bytes.Slice(value % Bytes.Length);
        source = source.Slice(0, Math.Min(source.Length, value >> 4));
        int hash = 17;
        Span<char> destination = stackalloc char[18];
        for (int size = 0; size <= destination.Length; size++)
        {
            for (int kind = 0; kind < 4; kind++)
            {
                destination.Clear();
                var status = Utf8.ToUtf16(source, destination.Slice(0, size), out int read, out int written, (kind & 1) == 0, (kind & 2) == 0);
                hash = ((hash * 31 + (int)status) * 31 + read) * 31 + written;
                foreach (char character in destination.Slice(0, written)) hash = hash * 31 + character;
            }
        }
        return hash;
    }

    private static int FromUtf16(int value)
    {
        var source = Characters.Slice(value % Characters.Length);
        source = source.Slice(0, Math.Min(source.Length, value >> 4));
        int hash = 17;
        Span<byte> destination = stackalloc byte[48];
        for (int size = 0; size <= destination.Length; size++)
        {
            for (int kind = 0; kind < 4; kind++)
            {
                destination.Clear();
                var status = Utf8.FromUtf16(source, destination.Slice(0, size), out int read, out int written, (kind & 1) == 0, (kind & 2) == 0);
                hash = ((hash * 31 + (int)status) * 31 + read) * 31 + written;
                foreach (byte part in destination.Slice(0, written)) hash = hash * 31 + part;
            }
        }
        return hash;
    }

    // Each of 1,114,112 code points in steps, half of a pair as U+FFFD.
    private static int RoundTrip(int value)
    {
        int hash = 17;
        Span<char> units = stackalloc char[2];
        Span<byte> bytes = stackalloc byte[4];
        Span<char> back = stackalloc char[2];
        for (int point = value; point < 0x110000; point += 1021)
        {
            bool pair = point >= 0x10000;
            units[0] = (char)(pair ? 0xD7C0 + (point >> 10) : point);
            units[1] = (char)(0xDC00 | point & 0x3FF);
            Utf8.FromUtf16(units.Slice(0, pair ? 2 : 1), bytes, out int read, out int length);
            Utf8.ToUtf16(bytes.Slice(0, length), back, out int count, out int written, replaceInvalidSequences: false);
            hash = (((hash * 31 + read) * 31 + length) * 31 + count) * 31 + written;
            hash = (hash * 31 + back[0]) * 31 + (written == 2 ? back[1] : 0);
        }
        return hash;
    }

    private static int Surrogates(int value)
    {
        char first = (char)(0xD6F0 + value * 8);
        char second = (char)(0xE010 - value * 8);
        return (char.IsSurrogate(first) ? 1 : 0) + (char.IsHighSurrogate(first) ? 2 : 0) + (char.IsLowSurrogate(first) ? 4 : 0) +
            (char.IsSurrogatePair(first, second) ? 8 : 0) + (char.IsSurrogatePair(second, first) ? 16 : 0) +
            (char.IsSurrogatePair(first, '\uDC00') ? 32 : 0) + (char.IsSurrogatePair('\uDBFF', second) ? 64 : 0);
    }

    private static int Unaligned(int value)
    {
        Span<byte> memory = stackalloc byte[32];
        for (int index = 0; index < memory.Length; index++) memory[index] = (byte)(index * 37 + value);
        int at = value & 15;
        ulong read = Unsafe.ReadUnaligned<ulong>(ref memory[at]);
        Unsafe.WriteUnaligned(ref memory[at + 3], (uint)read * 31);
        Unsafe.WriteUnaligned(ref memory[at / 2], (short)value);
        int hash = (int)(read ^ read >> 32);
        foreach (byte part in memory) hash = hash * 31 + part;
        return hash;
    }

    private static int Buffered(int value)
    {
        var writer = (value & 1) == 0 ? new ArrayBufferWriter<int>() : new ArrayBufferWriter<int>(value);
        int hash = writer.Capacity + writer.FreeCapacity + writer.WrittenCount + writer.WrittenSpan.Length;
        for (int round = 0; round < 12; round++)
        {
            var place = writer.GetSpan(round * value);
            int count = Math.Min(place.Length, round * 7 + value);
            for (int index = 0; index < count; index++) place[index] = index * round;
            writer.Advance(count);
            hash = ((hash * 31 + place.Length) * 31 + writer.Capacity) * 31 + writer.FreeCapacity;
            if (round == 8) writer.ResetWrittenCount();
            if (round == 3) writer.Clear();
        }
        foreach (int item in writer.WrittenSpan) hash = hash * 31 + item;
        hash = hash * 31 + writer.WrittenCount;
        Memory.Delete(writer);
        return hash;
    }

    public interface IDocument<TSelf> where TSelf : IDocument<TSelf>
    {
        static abstract int Kind { get; }

        static abstract TSelf Parse(ReadOnlySpan<byte> source, Arena arena);

        void Write(IBufferWriter<byte> output);
    }

    // What a library adds to every type of document.
    extension<T>(T) where T : IDocument<T>
    {
        private static T From(ReadOnlySpan<byte> source, Arena arena) => T.Parse(source, arena);
    }

    extension<T>(T document) where T : IDocument<T>
    {
        private int WriteTwice(IBufferWriter<byte> output)
        {
            document.Write(output);
            document.Write(output);
            return T.Kind;
        }
    }

    private sealed class Note : IDocument<Note>
    {
        public required string Text { get; set; }
        public required List<int> Lengths { get; init; }
        public Note? Next { get; set; }

        public static int Kind => 1;

        public static Note Parse(ReadOnlySpan<byte> source, Arena arena)
        {
            var lengths = arena.Own(new List<int>());
            for (int index = 0; index < source.Length; index += 3) lengths.Add(source[index]);
            string text = arena.String(source.Length, out var characters);
            for (int index = 0; index < characters.Length; index++) characters[index] = (char)(source[index] + index);
            return arena.Own(new Note { Text = text, Lengths = lengths });
        }

        public void Write(IBufferWriter<byte> output)
        {
            Utf8.FromUtf16(Text, output.GetSpan(Text.Length * 3), out _, out int written);
            output.Advance(written);
        }
    }

    private struct Number : IDocument<Number>
    {
        public required long Value;

        public static int Kind => 2;

        public static Number Parse(ReadOnlySpan<byte> source, Arena arena) => new Number { Value = source.Length };

        public readonly void Write(IBufferWriter<byte> output)
        {
            Unsafe.WriteUnaligned(ref output.GetSpan(8)[0], Value);
            output.Advance(8);
        }
    }

    private static int Written(int value)
    {
        using var arena = new Arena();
        var output = arena.Own(new ArrayBufferWriter<byte>());
        var note = Note.From(Bytes.Slice(0, value % Bytes.Length), arena);
        int hash = note.WriteTwice(output) + Number.From(Bytes.Slice(value % Bytes.Length), arena).WriteTwice(output) * 10;
        foreach (byte part in output.WrittenSpan) hash = hash * 31 + part;
        foreach (int length in note.Lengths) hash = hash * 31 + length;
        return hash;
    }

    // Everything an arena owns is there until it is emptied.
    private static int Read(int value)
    {
        var arena = new Arena();
        int hash = 17;
        for (int round = 0; round < 4; round++)
        {
            Note? last = null;
            for (int index = 0; index < value % 40; index++)
            {
                var next = Note.From(Bytes.Slice(index), arena);
                next.Next = last;
                last = next;
            }
            for (var note = last; note != null; note = note.Next) hash = (hash * 31 + note.Lengths.Count) * 31 + note.Text[note.Text.Length - 1];
            arena.String(0, out var none);
            hash = hash * 31 + none.Length;
            arena.Reset();
        }
        arena.Dispose();
        return hash;
    }

    private sealed class Header
    {
        public required string Name { get; init; }

        [SetsRequiredMembers]
        public Header(string name) => Name = name;
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    private static bool TryFind(int value, [NotNullWhen(true)] out Header? header)
    {
        header = value % 3 == 0 ? null : new Header(value % 3 == 1 ? "length" : "type");
        return header != null;
    }

    [DoesNotReturn]
    private static void Refuse(int value) => throw (value % 2 == 0 ? new NotSupportedException("no header") : new NotSupportedException());

    private static int Refused(int value)
    {
        try
        {
            if (!TryFind(value, out var header)) Refuse(value);
            int length = header.Name.Length;
            Memory.Delete(header);
            return length;
        }
        catch (NotSupportedException error)
        {
            return value % 2 == 0 ? -error.Message.Length : -1;
        }
    }
}
