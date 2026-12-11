using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.System;

/// <summary>
/// Minimal foundation entity so Phase 0 can produce a real initial EF Core migration.
/// </summary>
public class AppMeta : EntityBase
{
    public string Key { get; set; } = string.Empty;

    public string Value { get; set; } = string.Empty;
}
