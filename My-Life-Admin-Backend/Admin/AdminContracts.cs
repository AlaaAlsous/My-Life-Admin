namespace My_Life_Admin.Admin;

public sealed record AdminSettings(
    string Registration,
    long StoragePerUserBytes,
    long StorageTotalBytes,
    int? AiPerUser,
    int? AiTotal,
    bool? AiPaused);

public sealed record AdminUsage(
    int Accounts,
    int NewAccounts,
    long StorageBytes,
    long LargestUserBytes,
    int? AiToday);

public sealed record AdminStatus(AdminSettings Settings, AdminUsage Usage);

public sealed record AdminAccount(string Id, string Name, DateTime CreatedAt, long StorageBytes);

public sealed record AdminInvite(Guid Id, string Note, DateTime CreatedAt, DateTime ExpiresAt, DateTime? UsedAt);

public sealed record AdminInviteCreated(string Code, DateTime ExpiresAt);
