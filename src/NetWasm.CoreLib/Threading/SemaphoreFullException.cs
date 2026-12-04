// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Threading/SemaphoreFullException.cs
// NetWasm: formatter deserialization is not supported; the serialization constructor throws
// PlatformNotSupportedException, as the other exception types' do.

using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;

namespace System.Threading
{
    [Serializable]
    [TypeForwardedFrom("System, Version=2.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089")]
    public class SemaphoreFullException : SystemException
    {
        public SemaphoreFullException() : base(SR.Threading_SemaphoreFullException)
        {
        }

        public SemaphoreFullException(string? message) : base(message ?? SR.Threading_SemaphoreFullException)
        {
        }

        public SemaphoreFullException(string? message, Exception? innerException) : base(message ?? SR.Threading_SemaphoreFullException, innerException)
        {
        }

        [Obsolete(Obsoletions.LegacyFormatterImplMessage, DiagnosticId = Obsoletions.LegacyFormatterImplDiagId, UrlFormat = Obsoletions.SharedUrlFormat)]
        [EditorBrowsable(EditorBrowsableState.Never)]
#if NETWASM
        // NetWasm: formatter deserialization is not supported; each exception type's constructor names its type.
        protected SemaphoreFullException(SerializationInfo info, StreamingContext context) =>
            throw new PlatformNotSupportedException("SemaphoreFullException formatter deserialization is not available on this NetWasm platform.");
#else
        protected SemaphoreFullException(SerializationInfo info, StreamingContext context) : base(info, context)
        {
        }
#endif
    }
}
