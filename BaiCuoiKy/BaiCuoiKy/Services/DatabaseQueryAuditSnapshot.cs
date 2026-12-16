using System;
using System.Collections.Generic;

namespace BaiCuoiKy.Services
{
    public sealed class DatabaseQueryAuditSnapshot
    {
        public static readonly DatabaseQueryAuditSnapshot Empty = new();

        public IReadOnlyList<string> Tables { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> QueryFingerprints { get; init; } = Array.Empty<string>();
        public long RowsReturned { get; init; }
        public long RoomQueryRows { get; init; }
        public long SensitiveQueryRows { get; init; }
        public int QueryCount { get; init; }
        public int SensitiveQueryCount { get; init; }
        public int SlowQueryCount { get; init; }
        public double DatabaseDurationMs { get; init; }
    }
}
