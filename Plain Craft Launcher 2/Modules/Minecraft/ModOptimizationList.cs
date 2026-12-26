namespace PCL;

/// <summary>
///     优化及辅助模组的适用加载器分组。可组合使用（例如 <see cref="NeoForge"/> | <see cref="Fabric"/>）。
/// </summary>
[Flags]
public enum ModLoaderGroup
{
    /// <summary>
    ///     不适用于任何加载器。
    /// </summary>
    None = 0,

    /// <summary>
    ///     所有加载器通用。
    /// </summary>
    Common = 1,

    /// <summary>
    ///     Forge 专属。
    /// </summary>
    Forge = 2,

    /// <summary>
    ///     NeoForge 专属。
    /// </summary>
    NeoForge = 4,

    /// <summary>
    ///     Fabric 专属。
    /// </summary>
    Fabric = 8
}

/// <summary>
///     一条优化及辅助模组定义。
/// </summary>
public sealed class ModOptimizationEntry
{
    /// <summary>
    ///     中文显示名。
    /// </summary>
    public required string DisplayName { get; init; }

    /// <summary>
    ///     Modrinth 项目 slug。
    /// </summary>
    public required string Slug { get; init; }

    /// <summary>
    ///     适用加载器分组。
    /// </summary>
    public required ModLoaderGroup Group { get; init; }

    /// <summary>
    ///     NeoForge 下使用的替代 slug（例如 Oculus 在 NeoForge 下为 NeoOculus）。
    /// </summary>
    public string? NeoForgeSlug { get; init; }

    /// <summary>
    ///     随该模组一起下载的版本相关前置（例如「附魔描述」需要 Bookshelf / Prickle）。
    /// </summary>
    public IReadOnlyList<ModOptimizationDependency>? Dependencies { get; init; }

    /// <summary>
    ///     判断该模组是否适用于给定的加载器分组。
    /// </summary>
    public bool AppliesTo(ModLoaderGroup loaderGroup) =>
        (Group & loaderGroup) != 0;
}

/// <summary>
///     优化模组的版本相关前置依赖。
/// </summary>
public sealed class ModOptimizationDependency
{
    /// <summary>中文显示名。</summary>
    public required string DisplayName { get; init; }

    /// <summary>Modrinth 项目 slug。</summary>
    public required string Slug { get; init; }

    /// <summary>适用的最低 MC 版本（含）。为空表示不限制。</summary>
    public string? MinVersion { get; init; }

    /// <summary>适用的最高 MC 版本（含）。为空表示不限制。</summary>
    public string? MaxVersion { get; init; }

    public bool AppliesTo(string mcVersion)
    {
        if (!string.IsNullOrEmpty(MinVersion) && !McVersionComparer.CompareVersionGe(mcVersion, MinVersion)) return false;
        if (!string.IsNullOrEmpty(MaxVersion) && McVersionComparer.CompareVersion(mcVersion, MaxVersion) > 0) return false;
        return true;
    }
}

/// <summary>
///     优化及辅助模组清单。
/// </summary>
public static class ModOptimizationList
{
    public static readonly IReadOnlyList<ModOptimizationEntry> Mods = new List<ModOptimizationEntry>
    {
        // ===== 通用 =====
        new() { DisplayName = "实体渲染机制优化", Slug = "entityculling", Group = ModLoaderGroup.Common },
        new() { DisplayName = "铁氧体磁芯", Slug = "ferrite-core", Group = ModLoaderGroup.Common },
        new() { DisplayName = "苹果皮", Slug = "appleskin", Group = ModLoaderGroup.Common },
        new() { DisplayName = "JEI", Slug = "jei", Group = ModLoaderGroup.Common },
        new() { DisplayName = "现代化修复", Slug = "modernfix", Group = ModLoaderGroup.Common },
        new() { DisplayName = "玉", Slug = "jade", Group = ModLoaderGroup.Common },
        new() { DisplayName = "动态FPS", Slug = "dynamic-fps", Group = ModLoaderGroup.Common },
        new() { DisplayName = "鼠标手势", Slug = "mouse-tweaks", Group = ModLoaderGroup.Common },
        // 附魔描述的必需前置（依据 Modrinth 版本依赖数据）：1.21.1 及更早需要 Bookshelf，1.21.1 及以后需要 Prickle，1.21.1 两者都需要
        new()
        {
            DisplayName = "附魔描述", Slug = "enchantment-descriptions", Group = ModLoaderGroup.Common,
            Dependencies = new[]
            {
                new ModOptimizationDependency { DisplayName = "Bookshelf", Slug = "bookshelf-lib", MaxVersion = "1.21.1" },
                new ModOptimizationDependency { DisplayName = "Prickle", Slug = "prickle", MinVersion = "1.21.1" }
            }
        },
        new() { DisplayName = "Xaero的小地图", Slug = "xaeros-minimap", Group = ModLoaderGroup.Common },
        new() { DisplayName = "Xaero的世界地图", Slug = "xaeros-world-map", Group = ModLoaderGroup.Common },
        new() { DisplayName = "ImmediatelyFast", Slug = "immediatelyfast", Group = ModLoaderGroup.Common },
        // 键位冲突显示（Controlling）及其前置模组 Searchables
        new() { DisplayName = "Searchables", Slug = "searchables", Group = ModLoaderGroup.Common },
        new() { DisplayName = "键位冲突显示", Slug = "controlling", Group = ModLoaderGroup.Common },
        new() { DisplayName = "Zume", Slug = "zume", Group = ModLoaderGroup.Common },

        // ===== Forge =====
        new() { DisplayName = "Embeddium", Slug = "embeddium", Group = ModLoaderGroup.Forge },
        new() { DisplayName = "Oculus", Slug = "oculus", Group = ModLoaderGroup.Forge },
        // Tweakerge 及其前置模组 MaFgLib（Forge 与 NeoForge 都可用）
        new() { DisplayName = "MaFgLib", Slug = "mafglib", Group = ModLoaderGroup.Forge | ModLoaderGroup.NeoForge },
        new() { DisplayName = "Tweakerge", Slug = "tweakerge", Group = ModLoaderGroup.Forge | ModLoaderGroup.NeoForge },

        // ===== NeoForge 与 Fabric 共用 =====
        new() { DisplayName = "Sodium", Slug = "sodium", Group = ModLoaderGroup.NeoForge | ModLoaderGroup.Fabric },
        new() { DisplayName = "Iris Shaders", Slug = "iris", Group = ModLoaderGroup.NeoForge | ModLoaderGroup.Fabric },

        // ===== Fabric =====
        // Tweakeroo 及其前置模组 MaLiLib
        new() { DisplayName = "MaLiLib", Slug = "malilib", Group = ModLoaderGroup.Fabric },
        new() { DisplayName = "Tweakeroo", Slug = "tweakeroo", Group = ModLoaderGroup.Fabric }
    };
}
