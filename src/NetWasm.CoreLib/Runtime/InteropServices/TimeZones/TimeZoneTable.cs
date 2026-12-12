// Adapted from dotnet/runtime System.Private.CoreLib TimeZoneInfo.Unix.NonAndroid.cs (ParseTimeZoneIds).
// Upstream commit: deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Runtime.InteropServices.TimeZones
{
    using System.Collections.Generic;
    using System.Text;

    // The zone ids the asset's zone.tab lists, in its order; none when the asset has no zone.tab.
    internal static class TimeZoneTable
    {
        internal static List<string> ReadIds(TimeZoneAsset asset)
        {
            if (asset == null)
            {
                throw new ArgumentNullException();
            }
            var timeZoneIds = new List<string>();
            if (asset.ZoneTable == null)
            {
                return timeZoneIds;
            }

            var text = Encoding.UTF8.GetString(asset.ReadPayload(asset.ZoneTable));
            var start = 0;
            while (start < text.Length)
            {
                var end = text.IndexOf('\n', start);
                if (end < 0)
                {
                    end = text.Length;
                }
                var zoneTabFileLine = text.Substring(start, end - start);
                start = end + 1;
                if (zoneTabFileLine.Length == 0 || zoneTabFileLine[0] == '#')
                {
                    continue;
                }

                // the format of the line is "ISO 3166 territory code \t coordinates \t TimeZone Id \t comments"
                int firstTabIndex = zoneTabFileLine.IndexOf('\t');
                if (firstTabIndex >= 0)
                {
                    int secondTabIndex = zoneTabFileLine.IndexOf('\t', firstTabIndex + 1);
                    if (secondTabIndex >= 0)
                    {
                        string timeZoneId;
                        int startIndex = secondTabIndex + 1;
                        int thirdTabIndex = zoneTabFileLine.IndexOf('\t', startIndex);
                        if (thirdTabIndex >= 0)
                        {
                            int length = thirdTabIndex - startIndex;
                            timeZoneId = zoneTabFileLine.Substring(startIndex, length);
                        }
                        else
                        {
                            timeZoneId = zoneTabFileLine.Substring(startIndex);
                        }

                        if (!string.IsNullOrEmpty(timeZoneId))
                        {
                            timeZoneIds.Add(timeZoneId);
                        }
                    }
                }
            }

            return timeZoneIds;
        }
    }
}
