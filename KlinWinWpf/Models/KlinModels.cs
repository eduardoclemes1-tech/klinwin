using System.Collections.Generic;

namespace KlinWin.Models;

public enum ClientProfileKind
{
    OfficeBusiness,
    GamerPerformance,
    OldPcLight,
    SecurityHardening
}

public sealed class BloatAppItem
{
    public required string PackagePattern { get; init; }
    public required string DisplayName { get; init; }
    public required string Category { get; init; }
    public required string Description { get; init; }
    public bool RecommendedRemove { get; init; } = true;
    public bool SafeForOffice { get; init; } = true;

    public bool IsInstalled { get; set; }
    public bool SelectedForRemoval { get; set; }
}

public sealed class PolicyItem
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string GroupTag { get; init; }
    public required string ProfileTags { get; init; } // Ex: "ESCRITÓRIO • GAMER • PC ANTIGO"

    public bool InOfficeProfile { get; init; }
    public bool InGamerProfile { get; init; }
    public bool InOldPcProfile { get; init; }
    public bool InSecurityProfile { get; init; }

    public bool IsApplied { get; set; }
    public bool SelectedToApply { get; set; }

    public bool MatchesProfile(ClientProfileKind profile) => profile switch
    {
        ClientProfileKind.OfficeBusiness => InOfficeProfile,
        ClientProfileKind.GamerPerformance => InGamerProfile,
        ClientProfileKind.OldPcLight => InOldPcProfile,
        ClientProfileKind.SecurityHardening => InSecurityProfile,
        _ => false
    };
}

public sealed class ServiceItem
{
    public required string ServiceName { get; init; }
    public required string DisplayName { get; init; }
    public required string Description { get; init; }
    public required string RiskTag { get; init; } // "SEGURO" ou "OPCIONAL"
    public string DefaultStartType { get; init; } = "demand";
    public bool InOfficeProfile { get; init; }
    public bool InGamerProfile { get; init; }
    public bool InOldPcProfile { get; init; }
    public bool InSecurityProfile { get; init; }

    public bool ExistsOnSystem { get; set; }
    public string CurrentState { get; set; } = "Desconhecido";
    public bool IsDisabled { get; set; }

    public bool MatchesProfile(ClientProfileKind profile) => profile switch
    {
        ClientProfileKind.OfficeBusiness => InOfficeProfile,
        ClientProfileKind.GamerPerformance => InGamerProfile,
        ClientProfileKind.OldPcLight => InOldPcProfile,
        ClientProfileKind.SecurityHardening => InSecurityProfile,
        _ => false
    };
}

public sealed class WingetAppItem
{
    public required string PackageId { get; init; }
    public required string DisplayName { get; init; }
    public required string Category { get; init; }
    public required string Description { get; init; }
    public bool Selected { get; set; }
}

public sealed class TechnicianPreset
{
    public string Name { get; set; } = "Meu Padrão Técnico";
    public List<string> RemoveAppPatterns { get; set; } = new();
    public List<string> EnabledPolicies { get; set; } = new();
    public List<string> DisabledServices { get; set; } = new();
    public List<string> WingetPackageIds { get; set; } = new();
    public bool DisableTelemetryTasks { get; set; } = true;
}

public sealed class StartupEntry
{
    public required string Name { get; init; }
    public required string Command { get; init; }
    public required string ExePath { get; init; }
    public required string RegistryScope { get; init; } // "HKCU" ou "HKLM"
    public bool IsEnabled { get; set; }
}

public sealed class HardwareSummary
{
    public string CpuName { get; init; } = "Analisando...";
    public string GpuName { get; init; } = "Analisando...";
    public string Motherboard { get; init; } = "Analisando...";
    public string RamSpec { get; init; } = "Analisando...";
    public string DiskHealth { get; init; } = "Analisando...";
    public string BatteryInfo { get; init; } = "Desktop";
}

public sealed class SystemSnapshot
{
    public int ProcessCount { get; init; }
    public int RamUsedPercent { get; init; }
    public double RamUsedGb { get; init; }
    public double RamTotalGb { get; init; }
    public double DiskFreeGb { get; init; }
    public string WindowsVersionLabel { get; init; } = "Windows";
}
