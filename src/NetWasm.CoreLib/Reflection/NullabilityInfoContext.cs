// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Reflection
{
    // NetWasm's NullabilityInfoContext. Desktop reads a member's nullability by walking its custom attribute data and
    // its declaring module's attributes at run time: runtime reflection over metadata, which NetWasm does not provide.
    // The type binds so libraries that name it compile (System.Text.Json's reflection resolver does, behind
    // JsonSerializer.IsReflectionEnabledByDefault); every Create fails loudly with PlatformNotSupportedException.
    public sealed class NullabilityInfoContext
    {
        public NullabilityInfo Create(ParameterInfo parameterInfo)
        {
            ArgumentNullException.ThrowIfNull(parameterInfo);
            throw Unsupported();
        }

        public NullabilityInfo Create(PropertyInfo propertyInfo)
        {
            ArgumentNullException.ThrowIfNull(propertyInfo);
            throw Unsupported();
        }

        public NullabilityInfo Create(EventInfo eventInfo)
        {
            ArgumentNullException.ThrowIfNull(eventInfo);
            throw Unsupported();
        }

        public NullabilityInfo Create(FieldInfo fieldInfo)
        {
            ArgumentNullException.ThrowIfNull(fieldInfo);
            throw Unsupported();
        }

        private static PlatformNotSupportedException Unsupported() =>
            new("Reading nullability annotations at run time is unavailable on NetWasm.");
    }
}
