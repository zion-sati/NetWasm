// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/TypeUnloadedException.cs

using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;

namespace System
{
    [Serializable]
    [TypeForwardedFrom("mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089")]
    public class TypeUnloadedException : SystemException
    {
        public TypeUnloadedException()
            : base(SR.Arg_TypeUnloadedException)
        {
            HResult = HResults.COR_E_TYPEUNLOADED;
        }

        public TypeUnloadedException(string? message)
            : base(message ?? SR.Arg_TypeUnloadedException)
        {
            HResult = HResults.COR_E_TYPEUNLOADED;
        }

        public TypeUnloadedException(string? message, Exception? innerException)
            : base(message ?? SR.Arg_TypeUnloadedException, innerException)
        {
            HResult = HResults.COR_E_TYPEUNLOADED;
        }

        [Obsolete(Obsoletions.LegacyFormatterImplMessage, DiagnosticId = Obsoletions.LegacyFormatterImplDiagId, UrlFormat = Obsoletions.SharedUrlFormat)]
        [EditorBrowsable(EditorBrowsableState.Never)]
#if NETWASM
        // NetWasm: formatter deserialization is not supported; each exception type's constructor names its type.
        protected TypeUnloadedException(SerializationInfo info, StreamingContext context) =>
            throw new PlatformNotSupportedException("TypeUnloadedException formatter deserialization is not available on this NetWasm platform.");
#else
        protected TypeUnloadedException(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
        }
#endif
    }
}
