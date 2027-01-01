// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// An extern member without an attribute is one nwc implements.
#pragma warning disable CS0626
namespace System
{
    public class Object
    {
        public Object() { }

        // A destructor overrides what this one declares. Only Delete runs it.
        ~Object() { }

        // `x.GetType() == typeof(T)` and `!=` ask whether the object is exactly a T. Nothing else can be done with the answer.
        public extern Type GetType();

        public static bool ReferenceEquals(object left, object right) => left == right;

        public static bool Equals(object left, object right) => left == right || left != null && right != null && left.Equals(right);

        public virtual bool Equals(object other) => this == other;

        // Where the object is, which is the same as long as it lives.
        public virtual unsafe int GetHashCode()
        {
            object value = this;
            return (int)(*(nint*)&value >> 3);
        }

        public virtual string ToString() => NetWasm.Unsupported.Text();
    }
}
