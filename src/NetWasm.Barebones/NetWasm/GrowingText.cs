// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Runtime.CompilerServices;

namespace NetWasm
{
    // Where text goes that finds more memory when it needs it.
    internal interface ITextMemory
    {
        // The characters written so far.
        int Length { get; set; }

        // All the memory, the written characters first.
        Span<char> Characters { get; }

        // Makes room for at least so many characters more, or stops the program.
        void Grow(int added);
    }

    // Writes values and text to such memory. The memory is a struct, so each of its calls is a direct one. Every part of a program's text
    // calls these, so they stay out of line.
    internal static class GrowingText
    {
        // The most that a number takes without a format.
        private const int NumberLength = 32;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Append<TMemory, T>(ref TMemory memory, T value) where TMemory : struct, ITextMemory
        {
            int written;
            while (!ValueText.TryWrite(value, memory.Characters.Slice(memory.Length), out written)) memory.Grow(NumberLength);
            memory.Length += written;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Append<TMemory, T>(ref TMemory memory, T value, ReadOnlySpan<char> format) where TMemory : struct, ITextMemory
        {
            int written;
            while (!ValueText.TryWrite(value, memory.Characters.Slice(memory.Length), out written, format)) memory.Grow(NumberLength);
            memory.Length += written;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void AppendText<TMemory>(ref TMemory memory, ReadOnlySpan<char> text) where TMemory : struct, ITextMemory =>
            text.CopyTo(Extend(ref memory, text.Length));

        internal static void Repeat<TMemory>(ref TMemory memory, char value, int count) where TMemory : struct, ITextMemory =>
            Extend(ref memory, count).Fill(value);

        // A positive alignment puts the spaces before the text that starts at `start`, and a negative one after it.
        internal static void Align<TMemory>(ref TMemory memory, int start, int alignment) where TMemory : struct, ITextMemory
        {
            int length = memory.Length - start;
            int padding = Math.Abs(alignment) - length;
            if (padding <= 0) return;
            Extend(ref memory, padding);
            var text = memory.Characters.Slice(start, length + padding);
            if (alignment > 0) text.Slice(0, length).CopyTo(text.Slice(padding));
            text.Slice(alignment > 0 ? 0 : length, padding).Fill(' ');
        }

        // The next characters, for the caller to write.
        private static Span<char> Extend<TMemory>(ref TMemory memory, int count) where TMemory : struct, ITextMemory
        {
            int start = memory.Length;
            if (count > memory.Characters.Length - start) memory.Grow(count);
            memory.Length = start + count;
            return memory.Characters.Slice(start, count);
        }
    }
}
