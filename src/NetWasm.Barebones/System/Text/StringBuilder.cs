// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;
using NetWasm;

namespace System.Text
{
    // .NET's builder, with all its characters in one piece of memory that growing, Dispose and Delete free.
    public sealed class StringBuilder : IDisposable
    {
        private HeapText _text;

        public StringBuilder() { }

        public StringBuilder(int capacity) => _text.EnsureCapacity(capacity);

        public StringBuilder(string value) => Append(value);

        ~StringBuilder() => _text.Free();

        public void Dispose() => this.Delete();

        internal ReadOnlySpan<char> Characters => _text.Characters.Slice(0, _text.Length);

        public int Capacity => _text.Characters.Length;

        public int EnsureCapacity(int capacity)
        {
            _text.EnsureCapacity(capacity);
            return Capacity;
        }

        // Characters that this adds are zero.
        public int Length
        {
            get => _text.Length;
            set
            {
                if (value > Length) GrowingText.Repeat(ref _text, '\0', value - Length);
                else _text.Length = _text.Characters.Slice(0, value).Length;
            }
        }

        [IndexerName("Chars")]
        public char this[int index]
        {
            get => Characters[index];
            set => _text.Characters.Slice(0, Length)[index] = value;
        }

        public StringBuilder Append(char value)
        {
            GrowingText.Repeat(ref _text, value, 1);
            return this;
        }

        public StringBuilder Append(char value, int repeatCount)
        {
            GrowingText.Repeat(ref _text, value, repeatCount);
            return this;
        }

        public StringBuilder Append(string value) => Append(value.AsSpan());

        public StringBuilder Append(string value, int startIndex, int count) => Append(value.AsSpan().Slice(startIndex, count));

        public StringBuilder Append(ReadOnlySpan<char> value)
        {
            GrowingText.AppendText(ref _text, value);
            return this;
        }

        // Makes the room first: the other builder may be this one.
        public StringBuilder Append(StringBuilder value)
        {
            if (value == null) return this;
            int added = value.Length;
            _text.EnsureCapacity(checked(Length + added));
            return Append(value.Characters.Slice(0, added));
        }

        public StringBuilder Append(bool value) => AppendValue(value);
        public StringBuilder Append(sbyte value) => AppendValue(value);
        public StringBuilder Append(byte value) => AppendValue(value);
        public StringBuilder Append(short value) => AppendValue(value);
        public StringBuilder Append(ushort value) => AppendValue(value);
        public StringBuilder Append(int value) => AppendValue(value);
        public StringBuilder Append(uint value) => AppendValue(value);
        public StringBuilder Append(long value) => AppendValue(value);
        public StringBuilder Append(ulong value) => AppendValue(value);
        public StringBuilder Append(float value) => AppendValue(value);
        public StringBuilder Append(double value) => AppendValue(value);

        // A record's ToString calls it for each member that is an object.
        public StringBuilder Append(object value)
        {
            Unsupported.Text();
            return this;
        }

        public StringBuilder Append([InterpolatedStringHandlerArgument("")] ref AppendInterpolatedStringHandler handler) => this;

        public StringBuilder AppendLine() => Append('\n');

        public StringBuilder AppendLine(string value) => Append(value).Append('\n');

        public StringBuilder AppendLine([InterpolatedStringHandlerArgument("")] ref AppendInterpolatedStringHandler handler) => AppendLine();

        public StringBuilder Insert(int index, char value) => Insert(index, new ReadOnlySpan<char>(in value));

        public StringBuilder Insert(int index, string value) => Insert(index, value.AsSpan());

        public StringBuilder Insert(int index, ReadOnlySpan<char> value)
        {
            int moved = Characters.Slice(index).Length;
            GrowingText.Repeat(ref _text, '\0', value.Length);
            var text = _text.Characters.Slice(index);
            text.Slice(0, moved).CopyTo(text.Slice(value.Length));
            value.CopyTo(text);
            return this;
        }

        public StringBuilder Remove(int startIndex, int length)
        {
            var removed = _text.Characters.Slice(0, Length).Slice(startIndex, length);
            Characters.Slice(startIndex + length).CopyTo(_text.Characters.Slice(startIndex));
            _text.Length -= removed.Length;
            return this;
        }

        public StringBuilder Replace(char oldChar, char newChar) => Replace(oldChar, newChar, 0, Length);

        public StringBuilder Replace(char oldChar, char newChar, int startIndex, int count)
        {
            foreach (ref char character in _text.Characters.Slice(0, Length).Slice(startIndex, count))
            {
                if (character == oldChar) character = newChar;
            }
            return this;
        }

        public StringBuilder Clear()
        {
            _text.Length = 0;
            return this;
        }

        public void CopyTo(int sourceIndex, Span<char> destination, int count) =>
            Characters.Slice(sourceIndex, count).CopyTo(destination);

        public bool Equals(ReadOnlySpan<char> span) => Characters.SequenceEqual(span);

        public bool Equals(StringBuilder sb) => sb != null && Equals(sb.Characters);

        public override string ToString() => Unsupported.BuilderText();

        private StringBuilder AppendValue<T>(T value)
        {
            GrowingText.Append(ref _text, value);
            return this;
        }

        // C# turns an interpolated string into calls of the handler, which writes its parts into the builder.
        [InterpolatedStringHandler]
        public struct AppendInterpolatedStringHandler
        {
            private readonly StringBuilder _builder;

            public AppendInterpolatedStringHandler(int literalLength, int formattedCount, StringBuilder stringBuilder) => _builder = stringBuilder;

            public void AppendLiteral(string value) => _builder.Append(value);

            public void AppendFormatted<T>(T value) => GrowingText.Append(ref _builder._text, value);
            public void AppendFormatted<T>(T value, string format) => GrowingText.Append(ref _builder._text, value, format);

            public void AppendFormatted<T>(T value, int alignment)
            {
                int start = _builder.Length;
                AppendFormatted(value);
                GrowingText.Align(ref _builder._text, start, alignment);
            }

            public void AppendFormatted<T>(T value, int alignment, string format)
            {
                int start = _builder.Length;
                AppendFormatted(value, format);
                GrowingText.Align(ref _builder._text, start, alignment);
            }

            public void AppendFormatted(string value) => _builder.Append(value);
            public void AppendFormatted(string value, int alignment = 0, string format = null) => AppendFormatted(value.AsSpan(), alignment);

            public void AppendFormatted(ReadOnlySpan<char> value) => _builder.Append(value);

            public void AppendFormatted(ReadOnlySpan<char> value, int alignment = 0, string format = null)
            {
                int start = _builder.Length;
                _builder.Append(value);
                GrowingText.Align(ref _builder._text, start, alignment);
            }
        }
    }
}
